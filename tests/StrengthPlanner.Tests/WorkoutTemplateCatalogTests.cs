using System.Globalization;
using StrengthPlanner.Application.Templates;
using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Enums;

namespace StrengthPlanner.Tests;

/// <summary>
/// Šabloni nisu proizvoljni spiskovi vežbi: ostatak sistema se oslanja na njihov oblik,
/// a propisani volumen mora da stane u pojas koji isti taj sistem uči i nadgleda.
/// </summary>
public class WorkoutTemplateCatalogTests
{
    private static IReadOnlyList<string> ForLevel(WorkoutTemplateDay day, ExperienceLevel level, Goal goal = Goal.Hypertrophy) =>
        SessionComposition.ForLevel(day.Exercises, ExerciseCatalog.IsCompound, level, goal);

    [Fact]
    public void EveryTemplate_OnlyUsesSeededExercises()
    {
        // Generator baca izuzetak na nepoznat naziv tek pri pravljenju plana; ovo hvata
        // grešku u kucanju pre toga.
        foreach (var template in WorkoutTemplateCatalog.GetAll())
        {
            foreach (var day in template.Days)
            {
                foreach (var exercise in day.Exercises)
                {
                    Assert.True(
                        ExerciseCatalog.Find(exercise) is not null,
                        $"{template.Key}/{day.Name}: '{exercise}' nije među seed vežbama.");
                }
            }
        }
    }

    [Fact]
    public void EveryDay_ListsEachExerciseOnlyOnce()
    {
        foreach (var template in WorkoutTemplateCatalog.GetAll())
        {
            foreach (var day in template.Days)
            {
                Assert.Equal(
                    day.Exercises.Count,
                    day.Exercises.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            }
        }
    }

    [Fact]
    public void EveryTemplate_PutsCompoundsBeforeIsolations()
    {
        // SessionComposition bira vežbe po ovom redosledu; ako ga šablon ne poštuje,
        // izbor po nivou iskustva prestaje da ima smisla.
        foreach (var template in WorkoutTemplateCatalog.GetAll())
        {
            foreach (var day in template.Days)
            {
                var names = day.Exercises.ToList();
                var lastCompound = names.FindLastIndex(ExerciseCatalog.IsCompound);
                var firstIsolation = names.FindIndex(name => !ExerciseCatalog.IsCompound(name));

                if (lastCompound >= 0 && firstIsolation >= 0)
                {
                    Assert.True(
                        lastCompound < firstIsolation,
                        $"{template.Key}/{day.Name}: izolacija stoji pre složene vežbe.");
                }
            }
        }
    }

    /// <summary>
    /// Razlog postojanja ove grane. Napredni vežbač sme samo jednu složenu vežbu po
    /// treningu, pa mu je dan sa svega dve izolacije davao trening od tri vežbe.
    /// </summary>
    [Fact]
    public void EveryDay_GivesEveryLevelAFullSession()
    {
        // Pet vežbi je donja granica punog treninga: nijedan dan ni na jednom nivou ne
        // sme da padne ispod nje. Šabloni od pet i šest dana namerno nose četiri
        // izolacije po danu — na toj frekvenciji je manji volumen po treningu poenta —
        // pa napredni tamo dobija pet umesto šest vežbi.
        const int minimumFullSession = 5;

        foreach (var level in Enum.GetValues<ExperienceLevel>())
        {
            var ceiling = ExperienceProgramming.ExercisesPerSession(level);

            foreach (var template in WorkoutTemplateCatalog.GetAll())
            {
                foreach (var day in template.Days)
                {
                    var chosen = ForLevel(day, level);

                    Assert.InRange(chosen.Count, minimumFullSession, ceiling);
                }
            }
        }
    }

    [Fact]
    public void TemplatesOfFourDaysOrFewer_GiveEveryLevelTheFullSessionSize()
    {
        // Do četiri dana nedeljno nema razloga za skraćeni trening.
        foreach (var level in Enum.GetValues<ExperienceLevel>())
        {
            var wanted = ExperienceProgramming.ExercisesPerSession(level);

            foreach (var template in WorkoutTemplateCatalog.GetAll().Where(t => t.Days.Count <= 4))
            {
                foreach (var day in template.Days)
                {
                    var chosen = ForLevel(day, level);

                    Assert.True(
                        chosen.Count == wanted,
                        $"{level} {template.Key}/{day.Name}: {chosen.Count} vežbi umesto {wanted}.");
                }
            }
        }
    }

    [Fact]
    public void EveryDay_RespectsTheCompoundBudgetOfEveryLevel()
    {
        // Popunjavanje treninga ne sme da probije budžet složenih vežbi — a probija ga
        // samo kada dan nema dovoljno izolacija, što ovde više nije slučaj.
        foreach (var goal in Enum.GetValues<Goal>())
        foreach (var level in Enum.GetValues<ExperienceLevel>())
        {
            var budget = ExperienceProgramming.MaxCompoundsPerSession(level, goal);

            foreach (var template in WorkoutTemplateCatalog.GetAll())
            {
                foreach (var day in template.Days)
                {
                    var compounds = ForLevel(day, level, goal).Count(ExerciseCatalog.IsCompound);

                    Assert.True(
                        compounds <= budget,
                        $"{level} {goal} {template.Key}/{day.Name}: {compounds} složenih umesto najviše {budget}.");
                }
            }
        }
    }

    /// <summary>
    /// U bloku snage napredni vežbač dobija dve složene vežbe po treningu, a ne jednu. Pre
    /// ovog pravila Upper/Lower mu nijednom nedeljno nije davao veslanje, a Full Body (2
    /// dana) nije imao bench press. Potisak iznad glave Upper/Lower i dalje ne daje: oba
    /// dana za gornji deo ga navode tek kao treću složenu vežbu.
    /// </summary>
    [Fact]
    public void AdvancedLifter_GetsTwoCompoundsPerSession_InAStrengthBlock()
    {
        foreach (var template in WorkoutTemplateCatalog.GetAll())
        {
            foreach (var day in template.Days)
            {
                Assert.Equal(
                    2,
                    ForLevel(day, ExperienceLevel.Advanced, Goal.Strength).Count(ExerciseCatalog.IsCompound));
            }
        }

        var upperLower = WorkoutTemplateCatalog.GetByKey(WorkoutTemplateCatalog.UpperLowerKey)!;
        var week = upperLower.Days
            .SelectMany(day => ForLevel(day, ExperienceLevel.Advanced, Goal.Strength))
            .ToList();
        Assert.Contains("Barbell Row", week);

        var twoDay = WorkoutTemplateCatalog.GetByKey(WorkoutTemplateCatalog.FullBodyTwoDayKey)!;
        Assert.Contains("Bench Press", twoDay.Days.SelectMany(day => ForLevel(day, ExperienceLevel.Advanced, Goal.Strength)));
    }

    /// <summary>
    /// Priručnik naprednom vežbaču daje <i>"do 3 složene vežbe nedeljno"</i>, ali pravilo
    /// koje sistem primenjuje je <b>po treningu</b>, ne po nedelji. Na šest treninga
    /// nedeljno to ispadne šest složenih vežbi. Test pribeležava tu razliku umesto da se
    /// pravi da je nema: napredni vežbač koji hoće da ostane u okviru iz priručnika treba
    /// da bira šablon do tri dana nedeljno.
    /// </summary>
    [Fact]
    public void AdvancedLifter_GetsExactlyOneCompoundPerSession_WhichWeeklyMeansOnePerTrainingDay()
    {
        foreach (var template in WorkoutTemplateCatalog.GetAll())
        {
            var weeklyCompounds = template.Days
                .Sum(day => ForLevel(day, ExperienceLevel.Advanced).Count(ExerciseCatalog.IsCompound));

            Assert.Equal(template.Days.Count, weeklyCompounds);
        }
    }

    [Fact]
    public void EveryTemplate_RotatesTheOpeningCompoundAcrossDays()
    {
        // Napredni vežbač zadržava samo prvu složenu vežbu dana. Šablon koji svaki dan
        // otvara istim pokretom njemu daje nedelju bez ijedne druge složene vežbe.
        foreach (var template in WorkoutTemplateCatalog.GetAll())
        {
            var openers = template.Days
                .Select(day => day.Exercises.First())
                .ToList();

            Assert.Equal(openers.Count, openers.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        }
    }

    /// <summary>
    /// Priručnik (str. 3) traži bar jedan dan pauze između benča i potiska za ramena, između
    /// mrtvog dizanja i čučnja, „kao i bilo koju kombinaciju složenih vežbi koje angažuju
    /// slične mišiće". Legs Specialization je stavljao tri dana za noge jedan za drugim, a
    /// Full Body (4 dana) je početniku i srednjem nivou dvaput nedeljno stavljao dve vežbe za
    /// noge u uzastopne dane.
    ///
    /// Sličnost se meri porodicom pokreta izvedenom iz doprinosa mišićima, a ne zajedničkim
    /// mišićem: grupa „Back" sabira i lat (veslanje) i kičmene mišiće (mrtvo dizanje), pa bi
    /// „deli mišić" proglasio sukobom Upper/Lower, Upper/Lower x3, Upper/Lower + PPL i
    /// Push/Pull/Legs x2 - dan sa veslanjem ili zgibom pa dan sa RDL-om - što priručnik ne
    /// navodi i što nijedan takav program ne izbegava.
    /// </summary>
    [Fact]
    public void NoTwoConsecutiveDays_TrainTheSameMovementFamily()
    {
        // Četiri full-body treninga u sedam dana uvek imaju par uzastopnih dana, a svaki dan
        // tog šablona nosi vežbu za noge. Dozvoljen je tačno jedan par - RDL pa leg press - i
        // imenuje se: raspored koji bi sukob pomerio na čučanj pa RDL, ili front squat pa
        // čučanj, pada.
        var allowed = new HashSet<(string Template, string From, string To)>
        {
            (WorkoutTemplateCatalog.FullBodyFourDayKey, "Day B", "Day C")
        };
        var failures = new List<string>();

        foreach (var template in WorkoutTemplateCatalog.GetAll())
        {
            var days = template.Days.Count;

            foreach (var level in Enum.GetValues<ExperienceLevel>())
            foreach (var goal in Enum.GetValues<Goal>())
            {
                var compounds = template.Days
                    .Select(day => SessionComposition
                        .ForLevel(day.Exercises, ExerciseCatalog.IsCompound, level, goal)
                        .Where(ExerciseCatalog.IsCompound)
                        .ToList())
                    .ToList();
                var clashes = new List<string>();

                for (var index = 0; index < days; index++)
                {
                    var next = (index + 1) % days;
                    var gap = (TrainingWeekSchedule.OffsetFor(days, next, template.DayOffsets)
                               - TrainingWeekSchedule.OffsetFor(days, index, template.DayOffsets) + 7) % 7;

                    if (gap != 1)
                    {
                        continue;
                    }

                    var shared = compounds[index].Select(Family)
                        .Intersect(compounds[next].Select(Family))
                        .ToList();

                    if (shared.Count > 0
                        && !allowed.Contains((template.Key, template.Days[index].Name, template.Days[next].Name)))
                    {
                        clashes.Add($"{template.Days[index].Name} -> {template.Days[next].Name} ({string.Join(", ", shared)})");
                    }
                }

                if (clashes.Count > 0)
                {
                    failures.Add($"{level} {goal} {template.Key}: {string.Join("; ", clashes)}");
                }
            }
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    [Fact]
    public void EveryTemplateWeekShape_IsAValidWeek()
    {
        foreach (var template in WorkoutTemplateCatalog.GetAll().Where(template => template.DayOffsets is not null))
        {
            Assert.True(
                TrainingWeekSchedule.IsValidWeek(template.DayOffsets!, template.Days.Count),
                $"{template.Key}: raspored dana {string.Join(", ", template.DayOffsets!)} nije ispravna nedelja.");
        }
    }

    /// <summary>
    /// Porodica pokreta složene vežbe, izvedena iz njenih mišića: sve što radi kvadriceps,
    /// zadnju ložu ili gluteus je „noge" (čučanj, iskorak, pregib u kuku - hinge); inače
    /// odlučuje primarni mišić - grudi i ramena su guranje, leđa povlačenje.
    /// </summary>
    private static string Family(string exerciseName)
    {
        var muscles = ExerciseCatalog.Find(exerciseName)!.Muscles;

        if (muscles.Any(muscle => muscle.Muscle is "Quads" or "Hamstrings" or "Glutes"))
        {
            return "noge";
        }

        var primary = muscles.First(muscle => muscle.Contribution == 1.0m).Muscle;

        return primary is "Chest" or ExerciseCatalog.FrontDelts or ExerciseCatalog.SideDelts ? "guranje" : "povlačenje";
    }

    [Fact]
    public void EveryTemplate_HasUniqueDayLabels()
    {
        // Progresija spaja treninge iz uzastopnih nedelja po nazivu dana; dva ista
        // naziva u istom šablonu bi spojila pogrešne treninge.
        foreach (var template in WorkoutTemplateCatalog.GetAll())
        {
            var labels = template.Days.Select(day => day.Name).ToList();

            Assert.Equal(labels.Count, labels.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        }
    }

    [Fact]
    public void EveryTemplate_HasAUniqueKeyAndFitsTheWeek()
    {
        var keys = WorkoutTemplateCatalog.GetAll().Select(template => template.Key).ToList();
        Assert.Equal(keys.Count, keys.Distinct(StringComparer.OrdinalIgnoreCase).Count());

        var names = WorkoutTemplateCatalog.GetAll().Select(template => template.Name).ToList();
        Assert.Equal(names.Count, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());

        foreach (var template in WorkoutTemplateCatalog.GetAll())
        {
            Assert.InRange(template.Days.Count, 1, TrainingWeekSchedule.MaxDaysPerWeek);
        }
    }

    [Fact]
    public void Catalog_CoversEveryTrainingFrequencyFromTwoToSix()
    {
        var offered = WorkoutTemplateCatalog
            .GetAll()
            .Select(template => template.Days.Count)
            .ToHashSet();

        for (var days = 2; days <= 6; days++)
        {
            Assert.Contains(days, offered);
        }
    }

    /// <summary>
    /// Čarobnjak predlaže prvi šablon sa traženim brojem dana, pa redosled u katalogu odlučuje šta vežbač dobija
    /// (docs/features/plan-wizard-flow.md).
    /// </summary>
    [Theory]
    [InlineData(2, WorkoutTemplateCatalog.FullBodyTwoDayKey)]
    [InlineData(3, WorkoutTemplateCatalog.FullBodyKey)]
    [InlineData(4, WorkoutTemplateCatalog.UpperLowerKey)]
    [InlineData(5, WorkoutTemplateCatalog.UpperLowerPushPullLegsKey)]
    [InlineData(6, WorkoutTemplateCatalog.PushPullLegsSixDayKey)]
    public void TheFirstTemplateOfEachFrequency_IsTheOneTheWizardSuggests(int days, string expectedKey)
    {
        Assert.Equal(expectedKey, WorkoutTemplateCatalog.GetAll().First(template => template.Days.Count == days).Key);
    }

    [Fact]
    public void GetByKey_IsCaseInsensitiveAndReturnsNullForUnknownKeys()
    {
        Assert.NotNull(WorkoutTemplateCatalog.GetByKey("FULL-BODY-4"));
        Assert.Null(WorkoutTemplateCatalog.GetByKey("nope"));
    }

    [Fact]
    public void HigherFrequencyTemplates_CarryFewerCompoundsPerSession()
    {
        // Priručnik: pri većoj frekvenciji "ključno je smanjiti volumen po treningu",
        // jer se ista mišićna grupa pogađa više puta nedeljno.
        var compoundsPerSession = WorkoutTemplateCatalog
            .GetAll()
            .ToDictionary(
                template => template.Key,
                template => template.Days.Max(day => day.Exercises.Count(ExerciseCatalog.IsCompound)));

        Assert.True(
            compoundsPerSession[WorkoutTemplateCatalog.PushPullLegsSixDayKey]
            < compoundsPerSession[WorkoutTemplateCatalog.PushPullLegsKey],
            "Šestodnevni šablon nosi bar onoliko složenih vežbi po treningu koliko i trodnevni.");
    }

    /// <summary>
    /// Najvažniji test u fajlu: nedeljni volumen koji šablon propisuje mora da stane
    /// između MEV i MRV za svaku mišićnu grupu koju uopšte pogađa. Plan koji već na
    /// startu stoji iznad MRV tera sistem u deload pre nego što je išta naučio, a plan
    /// ispod MEV ne stimuliše rast.
    /// </summary>
    [Theory]
    [InlineData(ExperienceLevel.Beginner, Goal.Hypertrophy)]
    [InlineData(ExperienceLevel.Intermediate, Goal.Hypertrophy)]
    [InlineData(ExperienceLevel.Advanced, Goal.Hypertrophy)]
    [InlineData(ExperienceLevel.Beginner, Goal.Strength)]
    [InlineData(ExperienceLevel.Intermediate, Goal.Strength)]
    [InlineData(ExperienceLevel.Advanced, Goal.Strength)]
    public void EveryTemplate_StaysUnderMrvForEveryMuscle(ExperienceLevel level, Goal goal)
    {
        // Plan koji već na startu stoji iznad MRV tera sistem u deload pre nego što je
        // išta naučio o korisniku. Blok snage ima najmanje dve složene vežbe po treningu (naprednom jednu više), pa se
        // proverava i on.
        var breaches = Breaches(level, (sets, band) => sets > band.Mrv, "prelazi MRV", band => band.Mrv, goal: goal);

        Assert.True(breaches.Count == 0, string.Join(Environment.NewLine, breaches));
    }

    /// <summary>
    /// Svaki šablon od tri dana naviše mora da dostigne MEV za svaku mišićnu grupu koju
    /// pogađa — plan ispod MEV ne stimuliše rast. Meri se na srednjem nivou, koji je
    /// referenca sistema (neskalirane seed granice, ponašanje nepromenjeno od početka).
    ///
    /// Početnik i napredni vežbač ostaju ispod MEV za pojedine grupe. Za naprednog je spisak
    /// zabeležen, sa uzrokom - vidi
    /// <see cref="AnAdvancedHypertrophyWeek_FallsBelowMev_OnlyWhereRecorded"/>.
    ///
    /// Jedan izuzetak, imenom: trbuh na Push/Pull/Legs. Srednji nivo uzima dve složene vežbe
    /// i četiri izolacije po treningu, pa tri dana imaju dvanaest mesta za izolacije, i sva su
    /// zauzeta. Kad je rame podeljeno na glave (R5), bočnom deltoidu je trebalo drugo bočno
    /// podizanje, jer jedno sa pola potiska iznad glave daje 6 serija naspram MEV-a 8. Mesto je
    /// uzeo Cable Crunch sa Pull dana, po istom pravilu kao u
    /// <see cref="EveryTemplate_TrainsEveryMajorMuscleGroup"/>: kad nema mesta, ustupaju
    /// trbuh i listovi.
    ///
    /// Drugi izuzetak, imenom (R20, leđa po glavama): latovi na Push/Pull/Legs. Pull dan srednjem nivou daje dve
    /// složene vežbe, jedno veslanje i jedan zgib, po 4 serije, a MEV jedne glave je 5. Propis je dakle za jednu
    /// seriju ispod, ali balansiranje tu seriju dodaje (vežba se pomera najviše za dve): izmereno nad svim nedeljama,
    /// latovi ovog šablona na srednjem nivou u hipertrofiji ostaju iznad MEV-a. Zbirna grupa leđa je to krila.
    /// </summary>
    [Fact]
    public void TemplatesOfThreeDaysOrMore_ReachMevAtTheReferenceLevel()
    {
        const string NoRoomForAbs = "Intermediate Hypertrophy push-pull-legs/Abs: 4.0 serija je ispod MEV 6.";
        const string OneVerticalPull = "Intermediate Hypertrophy push-pull-legs/Lats: 4.0 serija je ispod MEV 5.";

        var breaches = Breaches(
            ExperienceLevel.Intermediate,
            (sets, band) => sets < band.Mev,
            "je ispod MEV",
            band => band.Mev,
            template => template.Days.Count >= 3);

        Assert.Contains(NoRoomForAbs, breaches);
        breaches.Remove(NoRoomForAbs);
        Assert.Contains(OneVerticalPull, breaches);
        breaches.Remove(OneVerticalPull);
        Assert.True(breaches.Count == 0, string.Join(Environment.NewLine, breaches));
    }

    /// <summary>
    /// Šabloni na kojima napredni, sa jednom složenom vežbom po treningu, ne dobija nijednu vežbu za jednu glavu
    /// leđa. Spisak je tačan: izuzetak koji prestane da važi mora da se skine.
    /// </summary>
    private static readonly HashSet<string> AdvancedPullingGaps =
    [
        "full-body-2/Upper Back",
        "push-pull-legs/Lats",
        "upper-lower-ppl/Upper Back",
        "legs-specialization/Upper Back",
    ];

    /// <summary>
    /// MEV provera gleda samo grupe koje šablon zaista pogađa, pa bi šablon mogao da je
    /// zaobiđe tako što grupu izostavi u celosti. Ovaj test zatvara tu rupu: velike
    /// grupe mora da pogodi svaki šablon, na svakom nivou.
    ///
    /// Listovi i trbuh nisu na spisku namerno — u trodnevnom rasporedu nema mesta za
    /// njih a da veće grupe ne padnu ispod MEV, i njihov izostanak je manja šteta.
    /// </summary>
    [Fact]
    public void EveryTemplate_TrainsEveryMajorMuscleGroup()
    {
        string[] major =
            ["Chest", ExerciseCatalog.Lats, ExerciseCatalog.UpperBack, ExerciseCatalog.SideDelts, "Quads", "Hamstrings", "Glutes", "Biceps", "Triceps"];

        foreach (var level in Enum.GetValues<ExperienceLevel>())
        {
            foreach (var template in WorkoutTemplateCatalog.GetAll())
            {
                var trained = WeeklySetsByMuscle(
                    template,
                    level,
                    ExperienceProgramming.StartingSetsPerExercise(level));

                foreach (var muscle in major)
                {
                    // Imenovani izuzeci (R20, AdvancedPullingGaps): napredni uzima jednu složenu vežbu po danu, pa
                    // dan za povlačenje ima ili vertikalno ili horizontalno. Zbirna grupa leđa je to krila.
                    if (level == ExperienceLevel.Advanced
                        && AdvancedPullingGaps.Contains($"{template.Key}/{muscle}"))
                    {
                        Assert.False(trained.ContainsKey(muscle), "Izuzetak više ne važi: ukloni ga.");
                        continue;
                    }

                    Assert.True(
                        trained.ContainsKey(muscle),
                        $"{level} {template.Key}: nijedna vežba ne pogađa {muscle}.");
                }
            }
        }
    }

    /// <summary>
    /// Pregib za zadnju ložu u ugrađenim šablonima je sedeći (A3): uz isti volumen dao je veći
    /// rast od ležećeg (Maeo i sar. 2021). Udeli su isti, pa nijedan test volumena ne vidi
    /// razliku; ovaj drži samu odluku. Leg Curl ostaje u katalogu zbog zatečenih planova.
    /// Incline Dumbbell Curl je samo u katalogu, jer je dokaz za njega slabiji (odluka D1).
    /// </summary>
    [Fact]
    public void BuiltInTemplates_CurlTheHamstringsSeated()
    {
        var exercises = WorkoutTemplateCatalog.GetAll()
            .SelectMany(template => template.Days)
            .SelectMany(day => day.Exercises)
            .ToList();

        Assert.DoesNotContain("Leg Curl", exercises);
        Assert.Contains("Seated Leg Curl", exercises);
        Assert.DoesNotContain("Incline Dumbbell Curl", exercises);
        Assert.NotNull(ExerciseCatalog.Find("Leg Curl"));
        Assert.NotNull(ExerciseCatalog.Find("Incline Dumbbell Curl"));
    }

    /// <summary>
    /// Kad u treningu nema mesta, ustupaju trbuh i listovi (vidi gore), i samo oni smeju da
    /// ostanu bez ijedne serije. Prethodni test proverava samo da li šablon mišić uopšte ima,
    /// a nivo koji uzima manje vežbi ume da ga izgubi u celosti; to se ovde broji na predlogu,
    /// po paru nivo × cilj, u osnovnoj nedelji ravnog bloka.
    ///
    /// Spisak je zabeležen tačno. Podela ramena (R5) mu je dodala pet parova: trbuh naprednog
    /// u hipertrofiji na oba Full Body šablona, listove naprednog na Full Body i trbuh
    /// početnika na Push/Pull/Legs, jer je drugo bočno podizanje uzelo mesto vežbe koju taj
    /// nivo više ne stigne (pregled #109).
    ///
    /// Podela leđa (R20) je dodala četiri para, imenom, sva za naprednog u hipertrofiji: gornja leđa na Full Body
    /// (2 dana), Legs Specialization i Upper/Lower + Push/Pull/Legs, i latovi na Push/Pull/Legs. Taj nivo uzima jednu
    /// složenu vežbu po danu i pet izolacija, pa se na danu za povlačenje bira ili vertikalno ili horizontalno:
    /// veslanje ili zgib ne stiže na red. Zbirna grupa leđa je to krila, jer je svaka od te dve vežbe punila celu.
    /// </summary>
    [Fact]
    public void OnlyAbsAndCalves_AreEverLeftWithoutASet()
    {
        var untrained = new SortedDictionary<string, int>();

        foreach (var template in WorkoutTemplateCatalog.GetAll())
        foreach (var level in Enum.GetValues<ExperienceLevel>())
        foreach (var goal in TemplateWeekSimulation.GrowthGoals)
        {
            var week = TemplateWeekSimulation.Build(template, level, goal, PeriodizationModel.Flat, 1);

            foreach (var seed in ExerciseCatalog.VolumeLandmarks.Where(seed => seed.Mev > 0))
            {
                if (week.Weekly(seed.Muscle) == 0m)
                {
                    var key = $"{template.Key}/{seed.Muscle}";
                    untrained[key] = untrained.GetValueOrDefault(key) + 1;
                }
            }
        }

        var recorded = new SortedDictionary<string, int>
        {
            ["full-body/Abs"] = 6,
            ["full-body/Calves"] = 6,
            ["legs-specialization/Upper Back"] = 1,
            ["full-body-2/Abs"] = 6,
            ["full-body-2/Calves"] = 5,
            ["full-body-2/Upper Back"] = 1,
            ["full-body-4/Abs"] = 5,
            ["full-body-4/Calves"] = 5,
            ["push-pull-legs/Abs"] = 2,
            ["push-pull-legs/Calves"] = 2,
            ["push-pull-legs/Lats"] = 1,
            ["push-pull-legs-6/Abs"] = 2,
            ["upper-lower-ppl/Abs"] = 2,
            ["upper-lower-ppl/Upper Back"] = 1,
        };

        Assert.Equal(
            recorded.Select(entry => $"{entry.Key}: {entry.Value}"),
            untrained.Select(entry => $"{entry.Key}: {entry.Value}"));
    }

    /// <summary>
    /// Nivo čije granice volumena stoje više ne sme da krene sa manje serija po vežbi. Do
    /// runde 14 je napredni nivo imao granice ×1.2 i 3 serije, a srednji ×1.0 i 4: propis
    /// naprednog je bio ispod njegovog MEV-a u 153 od 240 nedelja-mišića (hipertrofija, ravan
    /// model, šabloni od tri dana naviše), a razliku je krpilo balansiranje.
    /// </summary>
    [Fact]
    public void AHigherVolumeBand_NeverStartsWithFewerSetsPerExercise()
    {
        var levels = Enum.GetValues<ExperienceLevel>();

        foreach (var higher in levels)
        foreach (var lower in levels.Where(level =>
                     ExperienceProgramming.LandmarkScale(level) < ExperienceProgramming.LandmarkScale(higher)))
        {
            Assert.True(
                ExperienceProgramming.StartingSetsPerExercise(higher) >= ExperienceProgramming.StartingSetsPerExercise(lower),
                $"{higher} ima više granice od {lower}, a kreće sa manje serija.");
        }
    }

    /// <summary>
    /// Zabeležena granica sistema: gde napredni vežbač u bloku hipertrofije i posle
    /// balansiranja ostaje ispod svog MEV-a, i zašto. Meri se osnovna nedelja ravnog modela na
    /// šablonima od tri dana naviše; spisak mora da se poklopi tačno, pa se svaka promena
    /// šablona, sastava ili granica ovde vidi. Mišić koji šablon uopšte ne trenira se čita kao
    /// nula serija, a ne preskače se - inače bi najveći mogući manjak nestao bez traga.
    ///
    /// Dva uzroka, i test za svaki par proverava koji je:
    ///
    /// <list type="bullet">
    /// <item><b>Granica serija po treningu</b> (11): MEV naprednog za grudi i leđa je 12, pa
    /// mišić koji se trenira u jednom treningu nedeljno ostaje na 11 - a bez granice bi
    /// balansiranje doseglo MEV. Grudi na Push/Pull/Legs, i leđa na Upper/Lower +
    /// Push/Pull/Legs, gde Upper dan naprednom zadržava samo bench.</item>
    /// <item><b>Sastav treninga</b>: MEV se ne doseže ni bez granice. Napredni u hipertrofiji
    /// dobija jednu složenu vežbu po treningu (priručnikovo „do 3 složene nedeljno"), pa leđa
    /// na Push/Pull/Legs imaju samo jedno veslanje, a gluteusi i zadnja loža volumen dobijaju
    /// iz složenih vežbi. Listovi i trbuh na Full Body imaju po jednu vežbu nedeljno, a ona
    /// staje na 5 serija.</item>
    /// </list>
    ///
    /// Zamenio je test koji je granicu tvrdio zbirom (3 dana × 6 vežbi × 3 serije = 54 naspram
    /// zbira MEV vrednosti 90). Taj račun je bio pogrešan: serija složene vežbe puni više
    /// grupa. Sa 4 serije je i dalje prolazio (72 &lt; 90).
    /// </summary>
    [Fact]
    public void AnAdvancedHypertrophyWeek_FallsBelowMev_OnlyWhereRecorded()
    {
        const string SessionCeiling = "granica po treningu";
        const string Composition = "sastav treninga";

        var recorded = new Dictionary<string, string>
        {
            ["full-body/Glutes"] = Composition,
            ["full-body/Calves"] = Composition,
            ["full-body/Abs"] = Composition,
            ["push-pull-legs/Chest"] = SessionCeiling,
            ["push-pull-legs/Lats"] = Composition,
            ["push-pull-legs/Hamstrings"] = Composition,
            ["push-pull-legs/Glutes"] = Composition,
            ["full-body-4/Glutes"] = Composition,
            ["full-body/Upper Back"] = Composition,
            ["legs-specialization/Upper Back"] = Composition,
            ["upper-lower-ppl/Upper Back"] = Composition,
            // Od #200 izolacija staje na 5 serija. Na oba Full Body šablona napredni za grudi ima samo dve izolacije (10
            // uz MEV 12), a na Upper/Lower za gornja leđa pola Face Pull-a i pola mrtvog dizanja (5,5 uz MEV 6).
            ["full-body/Chest"] = Composition,
            ["full-body-4/Chest"] = Composition,
            ["upper-lower/Upper Back"] = Composition,
            ["upper-lower-x3/Upper Back"] = Composition,
        };

        var found = new Dictionary<string, string>();

        foreach (var template in WorkoutTemplateCatalog.GetAll().Where(template => template.Days.Count >= 3))
        {
            var week = TemplateWeekSimulation.Build(
                template,
                ExperienceLevel.Advanced,
                Goal.Hypertrophy,
                PeriodizationModel.Flat,
                Periodization.BaseWeekNumber(PeriodizationModel.Flat));
            var withoutCeiling = WeeklySetAllocation.Project(
                week.Slots,
                week.AllocatedWithoutSessionCeiling(),
                new Dictionary<Guid, decimal>());

            foreach (var seed in ExerciseCatalog.VolumeLandmarks)
            {
                var mev = ExperienceProgramming
                    .ScaleLandmarks(new VolumeLandmarkValues(seed.Mev, seed.Mav, seed.Mrv), ExperienceLevel.Advanced)
                    .Mev;
                var muscleGroupId = TemplateWeekSimulation.MuscleId(seed.Muscle);

                if (week.Weekly(seed.Muscle) >= mev)
                {
                    continue;
                }

                found[$"{template.Key}/{seed.Muscle}"] = withoutCeiling.GetValueOrDefault(muscleGroupId) >= mev
                    ? SessionCeiling
                    : Composition;
            }
        }

        Assert.Equal(
            recorded.OrderBy(entry => entry.Key).Select(entry => $"{entry.Key}: {entry.Value}"),
            found.OrderBy(entry => entry.Key).Select(entry => $"{entry.Key}: {entry.Value}"));
    }

    /// <summary>
    /// Ono što uputstvo kaže o šablonima koje naprednom preporučuje, drži test. Do podele leđa (R20) i granice serija
    /// po izolaciji (#200) Upper/Lower x3 mu je davao MEV za svaki mišić u svakoj nedelji. Sada:
    ///
    /// - u bloku snage izolacija staje na 4, a bočni deltoid i listovi na Upper/Lower (4 dana) imaju po dve vežbe nedeljno,
    ///   dakle 8 uz MEV 10. Na x3 to važi samo za bočni deltoid. Biceps ima jednu izolaciju;
    /// - u hipertrofiji gornja leđa imaju 5 do 5,5 uz MEV 6: napredni uzima jednu složenu vežbu po treningu, a na Upper danima
    ///   su to benč i zgib, pa veslanja nema i ostaju Face Pull i mrtvo dizanje, svaki sa pola serije.
    /// </summary>
    [Fact]
    public void TheTemplatesTheGuideRecommends_GiveAnAdvancedLifterMev_WhereTheGuideSays()
    {
        var offered = new[] { PeriodizationModel.Flat, PeriodizationModel.LinearRising, PeriodizationModel.Inverse };
        var belowMev = new List<string>();

        foreach (var key in new[] { WorkoutTemplateCatalog.UpperLowerThreeXKey, WorkoutTemplateCatalog.UpperLowerKey })
        foreach (var goal in TemplateWeekSimulation.GrowthGoals)
        foreach (var model in offered)
        {
            var template = WorkoutTemplateCatalog.GetByKey(key)!;

            for (var weekNumber = 1; weekNumber <= Periodization.DurationWeeks(model); weekNumber++)
            {
                if (Periodization.ForWeek(model, weekNumber, 8, 12, 1, 3).IsDeload)
                {
                    continue;
                }

                var week = TemplateWeekSimulation.Build(template, ExperienceLevel.Advanced, goal, model, weekNumber);

                foreach (var seed in ExerciseCatalog.VolumeLandmarks)
                {
                    var mev = ExperienceProgramming
                        .ScaleLandmarks(new VolumeLandmarkValues(seed.Mev, seed.Mav, seed.Mrv), ExperienceLevel.Advanced)
                        .Mev;

                    if (week.Weekly(seed.Muscle) < mev)
                    {
                        belowMev.Add($"{key} {goal} {seed.Muscle}");
                    }
                }
            }
        }

        Assert.Equal(
            new[]
            {
                // Svih trinaest trenažnih nedelja (3 ravne, 5 linearnih, 5 obrnutih), jer je granica ista u svakoj.
                "upper-lower Strength Biceps: 13",
                "upper-lower Strength Calves: 13",
                "upper-lower Strength Side Delts: 13",
                "upper-lower Hypertrophy Upper Back: 13",
                "upper-lower-x3 Strength Side Delts: 13",
                "upper-lower-x3 Hypertrophy Upper Back: 13",
            }.Order(),
            belowMev.GroupBy(entry => entry).Select(group => $"{group.Key}: {group.Count()}").Order());
    }

    /// <summary>
    /// Blok snage na Full Body (3 dana) naprednom ostavlja biceps na 9.5 naspram MEV-a 10, samo
    /// u nedeljama koje nose seriju manje: prvoj linearnog i prve dve obrnutog.
    ///
    /// Leđa su tu stajala na 11 naspram 12, od #100 (mrtvo dizanje više ne puni leđa punim
    /// udelom). Ispravljena su tako što je na danu B Rear Delt Fly zamenjen sa Face Pull, koji
    /// isto radi zadnji deltoid a daje i pola serije za leđa, i tako što na danu C Hammer Curl
    /// stoji pre Face Pull-a. Izmereno nad svim ugrađenim nedeljama: parova nedelja-mišić ispod
    /// MEV-a ima 491 → 459, nijedan novi, i nijedna nedelja iznad MRV-a. Vežba za leđa umesto
    /// Leg Extension ili posle nje je istiskivala Skull Crusher, pa je padao triceps.
    ///
    /// Za biceps naprednog nije nađena zamena koja ne obara drugi mišić u istim nedeljama.
    /// </summary>
    [Fact]
    public void AnAdvancedStrengthBlockOnFullBody_FallsBelowMev_OnlyWhereRecorded()
    {
        var offered = new[] { PeriodizationModel.Flat, PeriodizationModel.LinearRising, PeriodizationModel.Inverse };
        var template = WorkoutTemplateCatalog.GetByKey(WorkoutTemplateCatalog.FullBodyKey)!;
        var belowMev = new List<string>();
        var untargeted = new SortedSet<string>();

        foreach (var model in offered)
        {
            for (var weekNumber = 1; weekNumber <= Periodization.DurationWeeks(model); weekNumber++)
            {
                if (Periodization.ForWeek(model, weekNumber, 8, 12, 1, 3).IsDeload)
                {
                    continue;
                }

                var week = TemplateWeekSimulation.Build(template, ExperienceLevel.Advanced, Goal.Strength, model, weekNumber);

                foreach (var seed in ExerciseCatalog.VolumeLandmarks)
                {
                    // Mišić koji nijedna vežba nedelje ne trenira nema cilj. Ne broji se kao
                    // rupa, ali se proverava ispod: mišić koji izgubi svaku vežbu ne sme da
                    // nestane iz testa neprimećeno.
                    if (week.TargetFor(seed.Muscle) is null)
                    {
                        untargeted.Add(seed.Muscle);
                        continue;
                    }

                    var mev = ExperienceProgramming
                        .ScaleLandmarks(new VolumeLandmarkValues(seed.Mev, seed.Mav, seed.Mrv), ExperienceLevel.Advanced)
                        .Mev;

                    if (week.Weekly(seed.Muscle) < mev)
                    {
                        var sets = week.Weekly(seed.Muscle).ToString("0.0", CultureInfo.InvariantCulture);
                        belowMev.Add($"{model} w{weekNumber} {seed.Muscle} {sets}");
                    }
                }
            }
        }

        // Leđa i zadnja loža su na spisku od podele ramena (R5), svaki za pola serije. Bočno
        // podizanje na danu C stoji ispred Seated Leg Curl-a, pa ga napredni, koji uzima četiri
        // izolacije, više ne dobija. A cilj zadnjeg deltoida u bloku snage stoji na pola puta od
        // MEV-a 0 do MAV-a, pa balansiranje skida seriju Face Pull-a, a sa njom pola serije leđa.
        Assert.Equal(
            new[]
            {
                // R20: leđa su tu bila 11.5 uz MEV 12 u tri nedelje. Podeljena, latovi stoje u zoni (zgib i
                // pulldown), a gornja leđa su ispod MEV-a 6 (3.5 do 5): napredni u bloku snage uzima dve složene vežbe po
                // treningu, i nijedna nije veslanje; ostaje Face Pull i pola mrtvog dizanja. Veslanje umesto drugog čučnja
                // (Front Squat na danu C) bi to popravilo, ali bi kvadriceps i gluteuse ostavilo bez drugog čučnja.
                // Od #200 Face Pull i Leg Curl staju na 4 serije, pa je zadnja loža pola serije do seriju i po ispod MEV-a 7 u
                // svakoj nedelji, a u nedeljama sa serijom manje ispod su i grudi i bočni deltoid.
                "Flat w1 Hamstrings 6.0",
                "Flat w1 Upper Back 4.5",
                "Flat w2 Hamstrings 6.0",
                "Flat w2 Upper Back 4.5",
                "Flat w3 Hamstrings 6.0",
                "Flat w3 Upper Back 4.5",
                "Inverse w1 Biceps 9.5",
                "Inverse w1 Chest 11.0",
                "Inverse w1 Hamstrings 5.5",
                "Inverse w1 Side Delts 9.5",
                "Inverse w1 Upper Back 3.5",
                "Inverse w2 Biceps 9.5",
                "Inverse w2 Chest 11.0",
                "Inverse w2 Hamstrings 5.5",
                "Inverse w2 Side Delts 9.5",
                "Inverse w2 Upper Back 3.5",
                "Inverse w3 Hamstrings 6.0",
                "Inverse w3 Upper Back 4.5",
                "Inverse w4 Hamstrings 6.0",
                "Inverse w4 Upper Back 4.5",
                "Inverse w5 Hamstrings 6.5",
                "Inverse w5 Upper Back 5.0",
                "LinearRising w1 Biceps 9.5",
                "LinearRising w1 Chest 11.0",
                "LinearRising w1 Hamstrings 5.5",
                "LinearRising w1 Side Delts 9.5",
                "LinearRising w1 Upper Back 3.5",
                "LinearRising w2 Hamstrings 6.0",
                "LinearRising w2 Upper Back 4.5",
                "LinearRising w3 Hamstrings 6.0",
                "LinearRising w3 Upper Back 4.5",
                "LinearRising w4 Hamstrings 6.5",
                "LinearRising w4 Upper Back 5.0",
                "LinearRising w5 Hamstrings 6.5",
                "LinearRising w5 Upper Back 5.0",
            }.Order(),
            belowMev.Order());

        // Trbuh i listovi su na danima B i C osmi po redu, pa ih naprednom u bloku snage sastav
        // treninga ne uzme.
        Assert.Equal(["Abs", "Calves"], untargeted);
    }

    /// <summary>
    /// Početnik na Full Body uzima samo dve izolacije po danu. Dok je na danu C Face Pull stajao
    /// pre Hammer Curl-a, nijedna od njegovih vežbi nije bila vežba za biceps, i biceps je stajao
    /// ispod MEV-a u 28 od 36 nedelja. Hammer Curl sada stoji pre Face Pull-a.
    /// </summary>
    [Theory]
    [InlineData(Goal.Hypertrophy)]
    [InlineData(Goal.Strength)]
    public void FullBody_GivesABeginnerADirectBicepsExercise(Goal goal)
    {
        var template = WorkoutTemplateCatalog.GetByKey(WorkoutTemplateCatalog.FullBodyKey)!;

        var exercises = template.Days
            .SelectMany(day => SessionComposition.ForLevel(day.Exercises, ExerciseCatalog.IsCompound, ExperienceLevel.Beginner, goal))
            .Select(name => ExerciseCatalog.Find(name)!);

        Assert.Contains(
            exercises,
            exercise => exercise.Muscles.Any(muscle => muscle.Muscle == "Biceps" && muscle.Contribution == 1.0m));
    }

    /// <summary>
    /// Dva treninga nedeljno ne mogu da dostignu MEV za većinu grupa — nema dovoljno
    /// mesta u nedelji. To nije greška šablona nego posledica frekvencije, pa šablon
    /// nosi upozorenje umesto da se pravi da je pun plan. Test postoji da bi ta razlika
    /// ostala namerna: ako neko jednog dana proširi dvodnevni šablon dovoljno da pređe
    /// MEV, upozorenje treba skloniti.
    /// </summary>
    [Fact]
    public void TwoDayTemplate_SitsBelowMevByDesign()
    {
        var twoDay = WorkoutTemplateCatalog.GetByKey(WorkoutTemplateCatalog.FullBodyTwoDayKey)!;

        Assert.False(string.IsNullOrWhiteSpace(twoDay.Note));

        var weeklySets = WeeklySetsByMuscle(
            twoDay,
            ExperienceLevel.Intermediate,
            ExperienceProgramming.StartingSetsPerExercise(ExperienceLevel.Intermediate));

        var belowMev = ExerciseCatalog.VolumeLandmarks
            .Where(seed => weeklySets.TryGetValue(seed.Muscle, out var sets) && sets < seed.Mev)
            .Select(seed => seed.Muscle)
            .ToList();

        Assert.NotEmpty(belowMev);
    }

    /// <summary>
    /// Šabloni sa poznatim ograničenjem nose upozorenje; ostali ne. Spisak je eksplicitan
    /// umesto izuzetka za jedan ključ, da dodavanje novog šablona s upozorenjem ne mora da
    /// menja ovaj test — samo da doda svoj ključ ovde.
    /// </summary>
    [Fact]
    public void OnlyTemplatesWithADisclosedLimitation_CarryAWarning()
    {
        string[] templatesWithKnownLimitations =
        [
            WorkoutTemplateCatalog.FullBodyTwoDayKey,
            WorkoutTemplateCatalog.PushPullLegsKey,
            WorkoutTemplateCatalog.UpperLowerThreeXKey,
            WorkoutTemplateCatalog.LegsSpecializationKey
        ];

        foreach (var template in WorkoutTemplateCatalog.GetAll())
        {
            if (templatesWithKnownLimitations.Contains(template.Key))
            {
                Assert.False(string.IsNullOrWhiteSpace(template.Note));
            }
            else
            {
                Assert.Null(template.Note);
            }
        }
    }

    private static List<string> Breaches(
        ExperienceLevel level,
        Func<decimal, VolumeLandmarkValues, bool> isBreach,
        string what,
        Func<VolumeLandmarkValues, int> limit,
        Func<WorkoutTemplate, bool>? include = null,
        Goal goal = Goal.Hypertrophy)
    {
        var setsPerExercise = ExperienceProgramming.StartingSetsPerExercise(level);
        var breaches = new List<string>();

        foreach (var template in WorkoutTemplateCatalog.GetAll().Where(include ?? (_ => true)))
        {
            var weeklySets = WeeklySetsByMuscle(template, level, setsPerExercise, goal);

            foreach (var seed in ExerciseCatalog.VolumeLandmarks)
            {
                if (!weeklySets.TryGetValue(seed.Muscle, out var sets))
                {
                    continue;
                }

                var band = ExperienceProgramming.ScaleLandmarks(
                    new VolumeLandmarkValues(seed.Mev, seed.Mav, seed.Mrv),
                    level);

                if (isBreach(sets, band))
                {
                    breaches.Add($"{level} {goal} {template.Key}/{seed.Muscle}: {sets} serija {what} {limit(band)}.");
                }
            }
        }

        return breaches;
    }

    private static Dictionary<string, decimal> WeeklySetsByMuscle(
        WorkoutTemplate template,
        ExperienceLevel level,
        int setsPerExercise,
        Goal goal = Goal.Hypertrophy)
    {
        var totals = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);

        foreach (var day in template.Days)
        {
            foreach (var exerciseName in ForLevel(day, level, goal))
            {
                var exercise = ExerciseCatalog.Find(exerciseName)!;

                foreach (var muscle in exercise.Muscles)
                {
                    // Isti obračun koji VolumeService koristi: doprinos puta broj serija.
                    totals[muscle.Muscle] =
                        totals.GetValueOrDefault(muscle.Muscle) + muscle.Contribution * setsPerExercise;
                }
            }
        }

        return totals;
    }
}
