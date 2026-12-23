import { DecimalPipe } from '@angular/common';
import {
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { extractErrorMessage } from '../../core/api/http-error';
import { SessionService } from '../../core/api/session.service';
import { ExerciseAlternativeDto, ExercisePlanDto, SetLogDto, WorkoutSessionDto } from '../../core/models/training.models';
import { MAX_LOAD_KG, WeightStepper } from '../../shared/components/weight-stepper/weight-stepper';
import { StatChip, StatChipTone } from '../../shared/components/stat-chip/stat-chip';
import { commitNumber } from '../../shared/number-field';
import { repRangeLabel } from '../../shared/rep-range-label';
import { isCalibrationEntry } from './calibration';
import { LoadInputNote, loadInputNote, zeroLoadWarning } from './load-input-note';
import { loadLabel } from './load-label';
import { NoteField } from './note-field';
import { RemoveExercise } from './remove-exercise';
import { REP_STEP_MAX, REP_STEP_MIN, SetDraft } from './set-draft';
import { SetFeedback, setFeedback } from './set-feedback';
import { SetSyncState } from './set-sync-state';
import { setsLine } from './sets-line';
import { repTargetFor } from './step-absorption';
import { platesHint, warmupHint } from './workout-aids';

let nextId = 0;

/** Zamena koju je lifter izabrao: vežba, i da li samo za ovaj trening ili do kraja bloka. */
export interface SwapChoice {
  exerciseId: string;
  thisSessionOnly: boolean;
}

/**
 * Jedna vežba na ekranu treninga: propis, unos sledeće serije, upisane serije, zamena i uklanjanje.
 *
 * Kartica je otvorena ili skupljena u jedan red (naziv, serije, broj); koja je otvorena, odlučuje ekran
 * (`current-exercise.ts`). Beleška, zamena i uklanjanje su u meniju sa tri tačke, jer su kao stalna
 * dugmad bili tri reda po vežbi (izveštaj o testiranju).
 *
 * Kartica ne piše na server ništa od onoga što ide kroz trening: serije idu kroz red na telefonu, a
 * to drži ekran treninga, koji zna za ceo trening (pauzu, ispravku završenog treninga, dupli dodir).
 * Kartica zato javlja šta je lifter uradio, a ekran odlučuje. Isto važi za zamenu: kartica učitava
 * ponudu, a zamenu šalje ekran, jer dok jedna zamena čeka, nijedna kartica ne sme da pošalje drugu
 * (pregled #180). Uklanjanje kartica šalje sama, kao `app-add-exercise`.
 */
@Component({
  selector: 'app-exercise-card',
  imports: [DecimalPipe, MatIconModule, MatMenuModule, WeightStepper, StatChip, NoteField, RemoveExercise, SetSyncState],
  templateUrl: './exercise-card.html',
  styleUrl: './exercise-card.scss',
})
export class ExerciseCard {
  private readonly sessionService = inject(SessionService);
  private readonly injector = inject(Injector);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly toggleButton = viewChild<ElementRef<HTMLButtonElement>>('toggleRef');
  private readonly menuButton = viewChild<ElementRef<HTMLButtonElement>>('menuButton');
  private readonly swapBox = viewChild<ElementRef<HTMLElement>>('swapBox');
  protected readonly noteField = viewChild(NoteField);
  private readonly removeExercise = viewChild(RemoveExercise);

  readonly plan = input.required<ExercisePlanDto>();
  readonly draft = input.required<SetDraft>();
  readonly status = input.required<string>();
  readonly canEnterSets = input(false);
  readonly isDeload = input(false);
  /** Serija koja se menja, ili null kad se dodaje nova. */
  readonly editingId = input<string | null>(null);
  /** Izmena serije ove vežbe čeka server. */
  readonly saving = input(false);
  /** Koliko vežbi ima trening: jedina vežba se ne uklanja. */
  readonly exerciseCount = input(1);
  /** Izbor zamene je otvoren samo na jednoj kartici; koja je to, zna ekran. */
  readonly swapOpen = input(false);
  /** Neka zamena u treningu čeka server; dok čeka, nijedna kartica ne šalje novu. */
  readonly swapping = input(false);
  /** Kartica je otvorena; skupljena pokazuje samo red sa nazivom i serijama. */
  readonly expanded = input(true);

  /** Lifter je dodirnuo naziv vežbe: otvori ili skupi karticu. */
  readonly expandedChange = output<boolean>();
  readonly draftChange = output<Partial<SetDraft>>();
  readonly submitted = output<void>();
  readonly editRequested = output<SetLogDto>();
  readonly editCancelled = output<void>();
  readonly deleteRequested = output<SetLogDto>();
  readonly swapOpenChange = output<boolean>();
  /** Izabrana vežba za zamenu i za koliko treninga; šalje je ekran. */
  readonly swapConfirmed = output<SwapChoice>();
  readonly removed = output<WorkoutSessionDto>();
  /** Poruka o grešci za traku iznad kartica. */
  readonly failed = output<string>();

  protected readonly rirOptions = [0, 1, 2, 3, 4, 5];
  protected readonly zeroLoadWarning = zeroLoadWarning;

  protected readonly swapOptions = signal<ExerciseAlternativeDto[] | null>(null);
  protected readonly swapChoice = signal('');
  /** Obrazloženje promenjenog broja serija je iza ikonice, ne stalno na kartici (izveštaj o testiranju). */
  protected readonly volumeReasonOpen = signal(false);
  protected readonly bodyId = `exercise-card-${nextId++}`;
  /**
   * Šta je izabrano u meniju. Radi se kad se meni zatvori: meni tada vrati fokus na tri tačke, a stavka ga
   * posle iscrtavanja vodi dalje (polje beleške, izbor zamene, potvrda uklanjanja).
   */
  private pendingMenuAction: (() => void) | null = null;
  private wasExpanded: boolean | null = null;

  private readonly isPlanned = computed(() => this.status() === 'Planned');
  private readonly isInProgress = computed(() => this.status() === 'InProgress');
  private readonly isCompleted = computed(() => this.status() === 'Completed');

  /**
   * Boja brojača serija. Zeleno tek kada je predlog ispunjen, crveno tek kada je trening
   * zatvoren ispod njega — dok trening traje, manjak serija nije greška nego stanje.
   */
  protected readonly setsTone = computed<StatChipTone>(() => {
    const plan = this.plan();
    if (plan.setLogs.length >= plan.targetSets) {
      return 'optimal';
    }

    return this.isCompleted() ? 'below' : 'neutral';
  });

  /**
   * Završen trening koji se ne ispravlja: serije su istorija, pa kartica ne crta polje za težinu ni savete
   * za unos (izveštaj o testiranju: ugašena dugmad i „unesi težinu po osećaju“ na završenom treningu).
   */
  protected readonly isHistory = computed(() => this.isCompleted() && !this.canEnterSets());

  /** Oznaka TM se objašnjava po snimku u seriji, kao što se i piše (`setLoad`), a ne po današnjem profilu. */
  protected readonly hasBodyweightSet = computed(() =>
    this.plan().setLogs.some((set) => set.bodyweightLoadKg > 0),
  );

  /** Sve propisane serije su upisane. */
  protected readonly isDone = computed(() => this.plan().setLogs.length >= this.plan().targetSets);

  /**
   * Red skupljene kartice: upisane serije, a dok ih nema, propis („4 × 8–12 · 80 kg“). Na završenom ili
   * preskočenom treningu vežba bez serija nije odrađena, a propis tu više ništa ne kaže.
   */
  protected readonly summary = computed(() => {
    const plan = this.plan();
    if (plan.setLogs.length > 0) {
      return setsLine(plan.setLogs);
    }

    if (!this.isPlanned() && !this.isInProgress()) {
      return 'nije odrađeno';
    }

    const load = plan.targetWeightKg == null ? '' : ` · ${loadLabel(plan.targetWeightKg, plan.isBodyweight)}`;
    return `${plan.targetSets} × ${this.repRange()}${load}`;
  });

  /** Propisana ponavljanja: `8–12`, ili samo `5` kada je propisan tačan broj. */
  protected readonly repRange = computed(() => repRangeLabel(this.plan().repRangeMin, this.plan().repRangeMax));

  /**
   * Broj ponavljanja ka kome se radi.
   *
   * Dupla progresija ide ka vrhu opsega, a kada ga sve serije dostignu, sledeći put ide
   * teže; kod propisa sa tačnim brojem ponavljanja (5x5) cilj je taj broj. Kod lakog tega,
   * gde je korak veliki u odnosu na težinu (bučica od 8 kg, korak 2 kg), cilj je viši - broj
   * ponavljanja na kome korak staje (vidi step-absorption.ts). Računa se iz težine koja se
   * unosi, jer server sudi o onome što je zaista podignuto. U deload nedelji je to vrh
   * opsega: posle deload-a se nastavlja od težine zarađene pre njega.
   */
  protected readonly repTarget = computed(() =>
    repTargetFor(this.plan(), this.draft().weightKg, this.isDeload()),
  );

  /**
   * Koliki je korak tega u odnosu na težinu koja se unosi, u procentima. Prikazuje se samo
   * kad je cilj ponavljanja iznad vrha opsega: tada je razlog upravo to što je korak velik.
   */
  protected readonly stepSharePercent = computed(() => {
    const totalKg = this.draft().weightKg + this.plan().bodyweightLoadKg;
    return totalKg > 0 ? Math.round((this.plan().weightStepKg / totalKg) * 100) : 0;
  });

  /** Serija koja se upravo unosi ili menja je kalibraciona (prva serija označene vežbe). */
  protected readonly isCalibrationSet = computed(() => {
    const editingId = this.editingId();
    const plan = this.plan();
    const editingSetNumber =
      editingId === null ? null : (plan.setLogs.find((log) => log.id === editingId)?.setNumber ?? null);
    return isCalibrationEntry(plan, editingSetNumber);
  });

  /** Napomena ispod unosa: šta ova serija znači za sledeći trening (vidi set-feedback.ts). */
  protected readonly feedback = computed<SetFeedback | null>(() =>
    // Otkaz kalibracione serije je propisan, a ne znak da je težina prevelika, pa napomena
    // o sledećem treningu tu nema šta da kaže.
    this.isCalibrationSet() ? null : setFeedback(this.plan(), this.draft(), this.isDeload()),
  );

  /** Napomena uz polje za težinu: jedna bučica, ili nula na vežbi koja se opterećuje. */
  protected readonly loadNote = computed<LoadInputNote>(() =>
    loadInputNote(this.plan().equipment, this.draft().weightKg),
  );

  /**
   * Koje ploče idu na šipku za težinu koja se unosi (samo složene vežbe sa šipkom). Prikazuje se
   * dok se trening sprema ili traje: na završenom ili preskočenom nema šta da se stavlja na šipku.
   */
  protected readonly platesHint = computed(() =>
    this.isPlanned() || this.isInProgress()
      ? platesHint(this.plan().equipment, this.plan().exerciseType, this.draft().weightKg)
      : null,
  );

  /** Predlog zagrevanja pre prve radne serije; samo dok trening traje. */
  protected readonly warmupHint = computed(() => {
    const plan = this.plan();
    return this.isInProgress()
      ? warmupHint(plan.equipment, plan.exerciseType, this.draft().weightKg, plan.weightStepKg, plan.setLogs.length)
      : null;
  });

  /**
   * „Prošli put“ sa izveštaja o testiranju: broj koji treba nadmašiti. Uz jednu težinu za sve serije
   * piše se jednom („80 kg × 10, 9, 8, 8“), a uz različite uz svaku seriju.
   */
  protected readonly lastTime = computed(() => {
    const last = this.plan().lastPerformance;
    // Na završenom treningu ga ni server ne šalje: prošli put služi da se nadmaši. Bez uslova bi red stajao
    // do osvežavanja strane, pa nestao.
    if (!last || last.sets.length === 0 || this.isHistory()) {
      return null;
    }

    if (last.commonLoadKg !== null) {
      const carriesBody = last.sets.some((set) => set.bodyweightLoadKg > 0);
      return `${loadLabel(last.commonLoadKg, carriesBody)} × ${last.sets.map((set) => set.reps).join(', ')}`;
    }

    return last.sets.map((set) => `${loadLabel(set.weightKg, set.bodyweightLoadKg > 0)} × ${set.reps}`).join(', ');
  });

  /**
   * Cilj po seriji danas. Važi samo na težini od prošlog puta (ponavljanja na drugoj težini se ne
   * porede serija po serija), i ne uz kalibraciju, gde je prva serija do otkaza.
   */
  protected readonly setTargets = computed(() => {
    const last = this.plan().lastPerformance;
    if (!last?.targetReps || last.commonLoadKg === null || this.plan().isCalibration) {
      return null;
    }

    return Math.abs(this.draft().weightKg - last.commonLoadKg) < 0.001 ? last.targetReps : null;
  });

  /** Cilj serije koja se upravo unosi ili menja, kad cilj po seriji važi. */
  protected readonly nextSetTarget = computed(() => {
    const targets = this.setTargets();
    if (!targets) {
      return null;
    }

    // Položaj u listi, i za seriju koja se dodaje i za onu koja se menja: brojevi serija posle brisanja
    // ostaju sa rupom (1, 3), pa bi se po broju dve serije brojale različito (pregled #182). Serija preko
    // propisanih ponavlja poslednji cilj, kao i dodatna serija danas na serveru.
    const editingId = this.editingId();
    const logs = this.plan().setLogs;
    const index = editingId === null ? logs.length : logs.findIndex((log) => log.id === editingId);
    return index < 0 ? null : targets[Math.min(index, targets.length - 1)];
  });

  /** Kalibracija se najavljuje dok se trening sprema i dok se serije upisuju. */
  protected readonly showsCalibration = computed(
    () => (this.isPlanned() || this.canEnterSets()) && this.isCalibrationSet(),
  );

  protected readonly canSubmit = computed(() => this.draft().reps >= REP_STEP_MIN && !this.saving());

  /**
   * Vežba se menja samo u treningu koji čeka i dok na njoj nema upisane serije - server traži
   * isto. Odrađen ili preskočen trening je istorija.
   */
  protected readonly canSwap = computed(
    () => (this.isPlanned() || this.isInProgress()) && this.plan().setLogs.length === 0,
  );

  /**
   * Vežba se uklanja pod istim uslovom kao zamena, i samo dok u danu ostaje bar jedna druga: trening bez
   * vežbe nije trening, a server to ne dozvoljava.
   */
  protected readonly canRemove = computed(() => this.canSwap() && this.exerciseCount() > 1);

  /**
   * Opterećenje jedne odrađene serije. Kod vežbe sa telesnom masom je upisana težina samo
   * ono što je dodato, pa se piše „TM + 5 kg".
   *
   * Gleda SNIMAK iz serije, a ne zastavicu plana: serija upisana pre nego što je telesna
   * masa postojala u računu nosi 0 i mora da se čita kao obična težina, jer se tako i
   * računala.
   */
  constructor() {
    // Kad se otvorena kartica skupi, nestaje dugme koje je imalo fokus („Dodaj seriju“ posle poslednje
    // serije), pa bi fokus pao na stranu. Vraća se na naziv vežbe, koji ostaje: tako čitač ekrana ostaje
    // na istom mestu. Samo ako je fokus bio u kartici: Safari dodirom ne daje fokus dugmetu, pa je posle
    // dodira na naziv druge vežbe fokus na strani, a fokus na ovoj kartici bi pomerio stranu sa vežbe koja
    // se upravo otvorila (pregled #184). Efekat se izvršava pre iscrtavanja, dok je dugme još u kartici.
    effect(() => {
      const expanded = this.expanded();
      const collapsed = this.wasExpanded === true && !expanded;
      this.wasExpanded = expanded;
      if (!collapsed) {
        return;
      }

      untracked(() => this.removeExercise()?.dismiss());
      if (!this.host.nativeElement.contains(document.activeElement)) {
        return;
      }

      afterNextRender(
        () => {
          const active = document.activeElement;
          if (active === null || active === document.body) {
            this.toggleButton()?.nativeElement.focus();
          }
        },
        { injector: this.injector },
      );
    });
  }

  protected toggle(): void {
    this.expandedChange.emit(!this.expanded());
  }

  protected chooseNote(): void {
    this.pendingMenuAction = () => this.noteField()?.open();
  }

  protected chooseSwap(): void {
    this.pendingMenuAction = () => this.openSwap();
  }

  protected chooseRemove(): void {
    this.pendingMenuAction = () => this.removeExercise()?.ask();
  }

  protected menuClosed(): void {
    const action = this.pendingMenuAction;
    this.pendingMenuAction = null;
    action?.();
  }

  /**
   * Beleška i uklanjanje ostaju u skupljenoj kartici, ali se njihova poruka o grešci tada ne vidi. Javlja
   * se ekranu, iznad kartica; na otvorenoj kartici stoji na svom mestu (pregled #184).
   */
  protected keptFailed(message: string): void {
    if (!this.expanded()) {
      this.failed.emit(message);
    }
  }

  protected focusMenuButton(): void {
    afterNextRender(() => this.menuButton()?.nativeElement.focus(), { injector: this.injector });
  }

  protected setLoad(set: SetLogDto): string {
    return loadLabel(set.weightKg, set.bodyweightLoadKg > 0);
  }

  protected setWeight(weightKg: number): void {
    this.draftChange.emit({ weightKg: clamp(weightKg, 0, MAX_LOAD_KG) });
  }

  protected stepReps(direction: 1 | -1): void {
    this.draftChange.emit({ reps: clamp(this.draft().reps + direction, REP_STEP_MIN, REP_STEP_MAX) });
  }

  /**
   * Prazno polje zadržava prethodni broj: `Number('')` je nula, pa je obrisano polje i dodir na
   * „Dodaj seriju“ upisivao seriju od jednog ponavljanja (G1), koja je ulazila u predlog sledeće
   * težine. Broj koji granica svede vraća se i u polje (`commitNumber`).
   */
  protected setReps(raw: string, field?: HTMLInputElement): void {
    const reps = commitNumber(
      raw,
      this.draft().reps,
      (typed) => clamp(Math.round(typed), REP_STEP_MIN, REP_STEP_MAX),
      field,
    );
    this.draftChange.emit({ reps });
  }

  protected setRir(rir: number): void {
    if (this.draft().isFailure) {
      return;
    }

    this.draftChange.emit({ rir });
  }

  /** Otkaz i RIR se isključuju — serija do otkaza po definiciji nema rezervu. */
  protected toggleFailure(): void {
    // RIR se namerno ne dira: gašenje otkaza mora da vrati izbor koji je korisnik
    // imao pre kvačice. Nula se šalje u submitSet-u i normalizuje na serveru.
    this.draftChange.emit({ isFailure: !this.draft().isFailure });
  }

  protected openSwap(): void {
    const planId = this.plan().id;
    this.swapOptions.set(null);
    this.swapChoice.set('');
    this.swapOpenChange.emit(true);
    afterNextRender(() => this.swapBox()?.nativeElement.focus(), { injector: this.injector });

    // Odgovor za karticu čiji izbor više nije otvoren se odbacuje (pregled #111). Za ponudu je to
    // samo urednost: zatvoren izbor se ne crta, a ponovno otvaranje briše staru ponudu. Za grešku nije:
    // kasna greška bi iznad kartica javila da ponuda nije učitana, dok je otvoren izbor druge kartice.
    this.sessionService.alternatives(planId).subscribe({
      next: (options) => {
        if (!this.swapOpen() || this.plan().id !== planId) {
          return;
        }
        this.swapOptions.set(options);
        this.swapChoice.set(options[0]?.exerciseId ?? '');
      },
      error: (err: unknown) => {
        if (!this.swapOpen() || this.plan().id !== planId) {
          return;
        }
        this.swapOpenChange.emit(false);
        this.failed.emit(extractErrorMessage(err, 'Ne mogu da učitam vežbe za zamenu.'));
      },
    });
  }

  protected cancelSwap(): void {
    this.swapOpenChange.emit(false);
    this.focusMenuButton();
  }

  /** Izabrana je vežba bloka koju je današnja zamena zamenila: to je povratak, ne nova zamena. */
  protected readonly swapChoiceIsReturn = computed(
    () => !!this.plan().replacedExerciseId && this.swapChoice() === this.plan().replacedExerciseId,
  );

  /**
   * Zamena samo za ovaj trening ide dok trening traje: server je odbija za trening koji nije počeo, jer
   * planiran trening prepisuju progresija, deload i nov maksimum (pregled #185).
   */
  protected readonly offersThisSessionOnly = computed(() => this.isInProgress());

  /** Koje je dugme pritisnuto, da „Menjam…“ piše na njemu, a ne na drugom. */
  protected readonly pressedThisSessionOnly = signal<boolean | null>(null);

  protected confirmSwap(thisSessionOnly: boolean): void {
    const exerciseId = this.swapChoice();
    if (!exerciseId || this.swapping()) {
      return;
    }

    this.pressedThisSessionOnly.set(thisSessionOnly);
    this.swapConfirmed.emit({ exerciseId, thisSessionOnly });
  }
}

function clamp(value: number, min: number, max: number): number {
  return Math.min(Math.max(value, min), max);
}
