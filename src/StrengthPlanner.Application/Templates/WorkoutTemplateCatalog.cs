namespace StrengthPlanner.Application.Templates;

/// <summary>
/// Ponuđeni šabloni treninga.
///
/// Šablon je <b>ponuda, a ne propis</b>: <see cref="Domain.Algorithms.SessionComposition"/>
/// iz njega bira onoliko vežbi koliko nivo iskustva dozvoljava. Zato svaki dan ovde nosi
/// više vežbi nego što ijedan trening zaista ima.
///
/// Tri pravila važe za svaki dan i na njih se oslanja ostatak sistema:
///
/// <list type="number">
/// <item><b>Složene vežbe idu prve.</b> Priručnik to i traži (<i>"Složene vežbe radiš pre
/// izolacionih vežbi, jer su zamornije"</i>), a izbor po nivou iskustva se gradi upravo
/// na tom redosledu.</item>
/// <item><b>Pet izolacija po danu.</b> Naprednom vežbaču pripada jedna složena vežba po
/// treningu i <i>"pretežno izolacije"</i>; bez pet izolacija njegov trening bi ostao kraći
/// od punog.</item>
/// <item><b>Prva složena vežba dana se rotira.</b> Napredni vežbač zadržava samo nju, pa
/// bi šablon koji svaki dan otvara čučnjem njemu dao nedelju bez ijednog gornjeg pokreta.</item>
/// </list>
///
/// Šabloni sa više dana namerno nose manje složenih vežbi po treningu: pri većoj
/// frekvenciji <i>"ključno je smanjiti volumen po treningu"</i>, jer se ista mišićna grupa
/// pogađa više puta nedeljno.
///
/// Redosled u spisku je pravilo: čarobnjak pita koliko dana nedeljno, pa predloži <b>prvi</b> šablon sa toliko dana.
/// (Prednost ima samo šablon od kog je vežbač krenuo, za njegov broj dana.)
/// Zašto baš te, sa merenjem: <c>docs/features/plan-wizard-flow.md</c>.
/// </summary>
public static class WorkoutTemplateCatalog
{
    public const string FullBodyTwoDayKey = "full-body-2";
    public const string FullBodyKey = "full-body";
    public const string PushPullLegsKey = "push-pull-legs";
    public const string UpperLowerKey = "upper-lower";
    public const string FullBodyFourDayKey = "full-body-4";
    public const string UpperLowerPushPullLegsKey = "upper-lower-ppl";
    public const string PushPullLegsSixDayKey = "push-pull-legs-6";
    public const string UpperLowerThreeXKey = "upper-lower-x3";
    public const string LegsSpecializationKey = "legs-specialization";

    private static readonly IReadOnlyList<WorkoutTemplate> Templates =
    [
        new(
            FullBodyTwoDayKey,
            "Full Body (2 dana)",
            [
                new("Day A",
                [
                    "Back Squat", "Bench Press", "Barbell Row",
                    "Seated Leg Curl", "Cable Fly", "Lateral Raise", "Triceps Pushdown", "Calf Raise"
                ]),
                // Drugo bočno podizanje je dodato kad je rame podeljeno na glave (R5): bočni
                // deltoid gradi samo ono, a sa jednim podizanjem nedeljno nije stizao do MEV-a
                // ni na jednom nivou. Stoji posle pregiba, jer bi ispred srednjem nivou uzelo
                // jedinu vežbu za biceps; dobija ga napredni, koji uzima pet izolacija.
                new("Day B",
                [
                    "Overhead Press", "Romanian Deadlift", "Lat Pulldown",
                    "Leg Extension", "Dumbbell Fly", "Straight-Arm Pulldown", "Barbell Curl", "Lateral Raise",
                    "Cable Crunch"
                ])
            ],
            // Dva treninga nedeljno ne staju u MEV za većinu mišićnih grupa — nema
            // dovoljno mesta u nedelji. Šablon ostaje jer je bolji od nijednog, ali
            // korisnik treba da zna šta bira.
            "Dva treninga nedeljno održavaju formu, ali za većinu mišića ostaju ispod "
            + "minimalnog efektivnog volumena, pa je rast mali. Ako možeš tri dana, biraj "
            + "trodnevni plan."),
        new(
            FullBodyKey,
            "Full Body",
            [
                // Bočno podizanje je prva izolacija ovog dana, a dodato je i na Day B i Day C.
                // Bočni deltoid gradi samo ono: sa jednim podizanjem na četvrtom mestu početnik ga
                // nije radio nijednom, a srednji nivo je imao 9 serija naspram MEV-a 8 i cilja 16
                // (R5, docs/features/shoulder-heads.md).
                new("Day A",
                [
                    "Back Squat", "Bench Press", "Barbell Row",
                    "Lateral Raise", "Seated Leg Curl", "Straight-Arm Pulldown", "Cable Fly", "Triceps Pushdown"
                ]),
                // Face Pull umesto Rear Delt Fly: isto radi zadnji deltoid, a daje i pola serije
                // za leđa. Bez toga napredni u bloku snage, koji uzima samo dve složene vežbe,
                // ostaje na 11 serija leđa naspram MEV-a 12, jer mrtvo dizanje leđima daje pola
                // (F16). Vežba za leđa na mestu Leg Extension ili posle nje bi istisnula Skull
                // Crusher, jedinu vežbu za triceps ovog dana (izmereno).
                new("Day B",
                [
                    "Overhead Press", "Deadlift", "Lat Pulldown",
                    "Leg Extension", "Face Pull", "Barbell Curl", "Skull Crusher", "Lateral Raise", "Cable Crunch"
                ]),
                // Hammer Curl pre Face Pull-a: početnik uzima samo dve izolacije, i ovako dobija
                // prvu direktnu vežbu za biceps u celom šablonu. Bočno podizanje zato stoji tek
                // posle njega, jer bi ispred početniku opet uzelo jedini biceps. Cena je Seated Leg Curl
                // naprednog u bloku snage (vidi AnAdvancedStrengthBlockOnFullBody_...).
                new("Day C",
                [
                    "Pull-up", "Front Squat", "Dumbbell Bench Press",
                    "Dumbbell Fly", "Hammer Curl", "Lateral Raise", "Face Pull", "Seated Leg Curl", "Calf Raise"
                ])
            ]),
        new(
            PushPullLegsKey,
            "Push/Pull/Legs",
            [
                // Bočno podizanje je prva izolacija Push dana i dodato je na Pull dan, umesto
                // Cable Crunch-a (trbuh ostaje na Legs danu). Sa jednim podizanjem nedeljno bočni
                // deltoid je imao 6 serija u propisu i 9 posle balansiranja, uz cilj 16:
                // balansiranje vežbu pomera najviše za dve serije. Face Pull je ostao, jer je to
                // jedini direktan rad za zadnji deltoid. Početnik zato ovde nema trbuh (R5).
                new("Push",
                [
                    "Bench Press", "Overhead Press", "Incline Bench Press",
                    "Lateral Raise", "Cable Fly", "Dumbbell Fly", "Triceps Pushdown", "Overhead Triceps Extension"
                ]),
                // Lat Pulldown umesto Seated Cable Row-a (R20, leđa po glavama): dok su leđa bila
                // zbirna, dva veslanja i jedan zgib su izgledali kao tri vežbe za leđa, a latovi su
                // imali jednu vežbu i 4-5 serija uz MEV 5-6. Sa pulldown-om imaju dve, a gornja leđa
                // zadržavaju veslanje (izmereno: docs/features/back-heads.md).
                new("Pull",
                [
                    "Barbell Row", "Pull-up", "Lat Pulldown",
                    "Face Pull", "Barbell Curl", "Lateral Raise", "Calf Raise", "Hammer Curl"
                ]),
                new("Legs",
                [
                    "Back Squat", "Romanian Deadlift", "Goblet Squat",
                    "Leg Extension", "Seated Leg Curl", "Calf Raise", "Machine Crunch", "Cable Crunch"
                ])
            ],
            // Svaki mišić jednom nedeljno, pa ceo nedeljni volumen grudi pada u Push dan.
            // Granica po treningu (TrainingConstants.MaxSetsPerMusclePerSession) ga tu
            // zaustavlja, i nedelja ostaje ispod MAV-a - to je frekvencija, ne greška.
            "Svaki mišić se ovde trenira jednom nedeljno. U jednom treningu korisno staje oko "
            + "11 serija za isti mišić, pa većina mišića može da ostane ispod ciljnog volumena. "
            + "Za više volumena biraj plan koji mišić trenira dva puta nedeljno."),
        new(
            UpperLowerKey,
            "Upper/Lower",
            [
                new("Upper A",
                [
                    "Bench Press", "Barbell Row", "Overhead Press",
                    "Cable Fly", "Lateral Raise", "Triceps Pushdown", "Barbell Curl", "Face Pull"
                ]),
                // Bočno podizanje na danu za noge, umesto Leg Extension-a: na Upper B je svaka
                // izolacija jedina za svoj mišić u danu, a kvadriceps ostaje iznad MEV-a od
                // čučnjeva, iskoraka i Leg Extension-a na Lower B (R5, izmereno). Stoji posle
                // listova: početnik uzima dve izolacije, a ovo su mu jedini listovi u nedelji.
                new("Lower A",
                [
                    "Back Squat", "Romanian Deadlift", "Bulgarian Split Squat",
                    "Seated Leg Curl", "Calf Raise", "Lateral Raise", "Machine Crunch", "Cable Crunch"
                ]),
                new("Upper B",
                [
                    "Pull-up", "Incline Bench Press", "Dumbbell Shoulder Press",
                    // Zadnji deltoid je pomeren ispred ruku. Sastav treninga uzima izolacije
                    // redom, pa sa poslednjeg mesta nikada nije ni stizao do srednjeg nivoa, a
                    // Face Pull je poslednji na Upper A i srednji nivo ni njega ne dobija.
                    "Dumbbell Fly", "Rear Delt Fly", "Overhead Triceps Extension", "Straight-Arm Pulldown", "Hammer Curl"
                ]),
                new("Lower B",
                [
                    "Deadlift", "Front Squat", "Hip Thrust",
                    "Leg Extension", "Cable Crunch", "Seated Leg Curl", "Calf Raise", "Machine Crunch"
                ])
            ]),
        new(
            FullBodyFourDayKey,
            "Full Body (4 dana)",
            [
                new("Day A",
                [
                    "Back Squat", "Bench Press",
                    "Seated Leg Curl", "Cable Fly", "Lateral Raise", "Triceps Pushdown", "Cable Crunch"
                ]),
                new("Day B",
                [
                    "Barbell Row", "Romanian Deadlift",
                    "Leg Extension", "Straight-Arm Pulldown", "Face Pull", "Barbell Curl", "Calf Raise"
                ]),
                new("Day C",
                [
                    "Overhead Press", "Leg Press",
                    "Seated Leg Curl", "Dumbbell Fly", "Rear Delt Fly", "Skull Crusher", "Machine Crunch"
                ]),
                new("Day D",
                [
                    "Pull-up", "Front Squat",
                    "Leg Extension", "Lateral Raise", "Hammer Curl", "Overhead Triceps Extension", "Calf Raise"
                ])
            ],
            // Svaki dan ovog šablona nosi vežbu za noge kao drugu složenu (čučanj, RDL, leg
            // press, front squat), a početnik i srednji nivo je zadržavaju. Podrazumevani
            // raspored za četiri dana (pon, uto, čet, pet) ih je dvaput stavljao u uzastopne
            // dane: čučanj pa RDL, leg press pa front squat. Priručnik traži bar dan između.
            // Četiri treninga u sedam dana uvek imaju bar jedan par uzastopnih dana; ovde je to
            // treći i četvrti dan (RDL pa leg press) - i to je i dalje par iz pravila (mrtvo pa
            // čučanj), izabran kao najblaži: čučanj na mašini posle pregiba u kuku, a ne čučanj
            // pa pregib, niti front squat pa čučanj. Napredni vežbač zadržava samo prvu složenu
            // vežbu dana (čučanj, veslanje, potisak, zgib) i nije imao sukob.
            DayOffsets: [0, 2, 3, 5]),
        new(
            UpperLowerPushPullLegsKey,
            "Upper/Lower + Push/Pull/Legs",
            [
                new("Upper",
                [
                    "Bench Press", "Barbell Row",
                    "Cable Fly", "Barbell Curl", "Triceps Pushdown", "Cable Crunch"
                ]),
                // Bočno podizanje umesto Leg Extension-a, koji ostaje na Legs danu: jedno podizanje
                // nedeljno (Push) je bočnom deltoidu davalo 6 serija u propisu i 9 posle
                // balansiranja, uz cilj 16 (R5).
                new("Lower",
                [
                    "Back Squat", "Romanian Deadlift",
                    "Seated Leg Curl", "Lateral Raise", "Calf Raise", "Machine Crunch"
                ]),
                new("Push",
                [
                    "Incline Bench Press", "Dumbbell Shoulder Press",
                    "Dumbbell Fly", "Lateral Raise", "Skull Crusher", "Cable Crunch"
                ]),
                new("Pull",
                [
                    "Pull-up", "Seated Cable Row",
                    "Straight-Arm Pulldown", "Hammer Curl", "Rear Delt Fly", "Machine Crunch"
                ]),
                new("Legs",
                [
                    "Leg Press", "Hip Thrust",
                    "Leg Extension", "Seated Leg Curl", "Calf Raise", "Cable Crunch"
                ])
            ]),
        new(
            PushPullLegsSixDayKey,
            "Push/Pull/Legs x2",
            [
                new("Push A",
                [
                    "Bench Press", "Overhead Press",
                    "Cable Fly", "Lateral Raise", "Triceps Pushdown", "Cable Crunch"
                ]),
                new("Pull A",
                [
                    "Barbell Row", "Lat Pulldown",
                    "Straight-Arm Pulldown", "Barbell Curl", "Calf Raise", "Cable Crunch"
                ]),
                // Bočno podizanje umesto Leg Extension-a, koji ostaje na Legs B: napredni je sa
                // jednim podizanjem nedeljno stajao ispod MEV-a za bočni deltoid (R5).
                new("Legs A",
                [
                    "Back Squat", "Romanian Deadlift",
                    "Seated Leg Curl", "Lateral Raise", "Calf Raise", "Cable Crunch"
                ]),
                new("Push B",
                [
                    "Incline Bench Press", "Dumbbell Shoulder Press",
                    "Dumbbell Fly", "Rear Delt Fly", "Skull Crusher", "Machine Crunch"
                ]),
                new("Pull B",
                [
                    "Pull-up", "Seated Cable Row",
                    "Rear Delt Fly", "Hammer Curl", "Dumbbell Curl", "Machine Crunch"
                ]),
                new("Legs B",
                [
                    "Leg Press", "Hip Thrust",
                    "Leg Extension", "Seated Leg Curl", "Calf Raise", "Machine Crunch"
                ])
            ]),
        new(
            UpperLowerThreeXKey,
            "Upper/Lower x3 (6 dana)",
            [
                new("Upper A",
                [
                    "Bench Press", "Barbell Row",
                    "Cable Fly", "Lateral Raise", "Triceps Pushdown", "Barbell Curl"
                ]),
                new("Lower A",
                [
                    "Back Squat", "Romanian Deadlift",
                    "Leg Extension", "Calf Raise", "Machine Crunch", "Cable Crunch"
                ]),
                new("Upper B",
                [
                    "Pull-up", "Incline Bench Press",
                    "Dumbbell Fly", "Overhead Triceps Extension", "Hammer Curl", "Rear Delt Fly"
                ]),
                new("Lower B",
                [
                    "Deadlift", "Front Squat",
                    "Seated Leg Curl", "Calf Raise", "Machine Crunch", "Cable Crunch"
                ]),
                new("Upper C",
                [
                    "Dumbbell Bench Press", "Seated Cable Row",
                    "Lateral Raise", "Skull Crusher", "Dumbbell Curl", "Face Pull"
                ]),
                new("Lower C",
                [
                    "Bulgarian Split Squat", "Hip Thrust",
                    // Ovaj dan nema izolaciju za noge: Seated Leg Curl i Leg Extension su svaki
                    // jednom potrošeni na Lower A/B, a treći put bi gurnuo kvadriceps ili
                    // zadnju ložu preko MRV na tri treninga za noge nedeljno (izmereno).
                    //
                    // Straight-Arm Pulldown tu stoji jer dan ima mesta u trajanju a nema ga u
                    // volumenu za noge — i to je provereno, ne pretpostavljeno. Izbaciti vežbu
                    // spušta trening naprednog vežbača na četiri vežbe (traži se najmanje pet),
                    // a zameniti je vežbom za noge gura kvadriceps preko MRV (16.5 uz MRV 16, na
                    // skali početnika). Dan je „za noge" po tome šta ga određuje, ne po tome da
                    // nijedna druga vežba ne sme da uđe.
                    //
                    // Ranije je ovde bio Face Pull. Kad mrtvo dizanje više ne puni leđa punim
                    // udelom, šablon nema nijednu izolaciju za leđa i napredni vežbač pada na
                    // 10.5 serija naspram MEV-a 12 u lakšim nedeljama periodizovanog bloka. Uz
                    // Straight-Arm Pulldown je 15 (F16).
                    "Straight-Arm Pulldown", "Calf Raise", "Machine Crunch", "Cable Crunch"
                ])
            ],
            // Šest treninga nedeljno je jedini raspored u katalogu koji dostiže tri puta
            // nedeljno po mišiću umesto uobičajena dva — vidi docs/features za literaturu.
            // Prednost postoji samo ako se svih šest treninga zaista odradi.
            "Šest treninga nedeljno je velika vremenska obaveza, a prednost u frekvenciji zavisi "
            + "od toga da li zaista odradiš sva tri treninga po grupi mišića — propušten dan vraća "
            + "tu grupu na dva puta nedeljno, kao kod četvorodnevnog Upper/Lower plana. Ako ne možeš "
            + "redovno da odradiš šest dana, četvorodnevni Upper/Lower ili Push/Pull/Legs x2 daju "
            + "sličan nedeljni volumen uz manje treninga."),
        new(
            LegsSpecializationKey,
            "Legs Specialization (5 dana)",
            [
                // Dani idu naizmenično: noge, gore, noge, gore, noge. Ranije su tri dana za noge
                // stajala jedan za drugim (prvi, drugi i treći dan), pa su noge radile tri dana
                // zaredom na svakom nivou. Sada noge padaju prvog, trećeg i šestog dana, a gornji
                // deo drugog i petog (pon, sre, sub i uto, pet kad blok počne u ponedeljak).
                // Bočno podizanje na danu za noge: taj dan ima vremena a nema volumena za noge
                // (runda 13), a bočni deltoid je sa jednim podizanjem nedeljno stajao ispod MEV-a
                // na svakom nivou (R5).
                new("Legs A",
                [
                    "Bulgarian Split Squat", "Leg Press",
                    "Lateral Raise", "Leg Extension", "Calf Raise", "Machine Crunch", "Cable Crunch"
                ]),
                new("Upper A",
                [
                    "Bench Press", "Barbell Row",
                    // Izolacija za leđa stoji ispred ruku: sastav treninga uzima izolacije
                    // redom, pa bi sa poslednjeg mesta do srednjeg nivoa nikada ne bi stigla.
                    "Straight-Arm Pulldown", "Cable Fly", "Lateral Raise", "Triceps Pushdown", "Barbell Curl"
                ]),
                new("Legs B",
                [
                    "Single-Leg Romanian Deadlift", "Front Squat",
                    "Seated Leg Curl", "Calf Raise", "Machine Crunch", "Cable Crunch"
                ]),
                // Seated Cable Row posle zgiba (R20): gornja leđa su imala jedno veslanje nedeljno
                // (Upper A) i bila ispod MEV-a u svakoj nedelji. Stoji drugi, jer zgib ostaje glavno
                // dizanje dana; ovo je dan za gornje telo, pa ne istiskuje noge.
                new("Upper B",
                [
                    "Pull-up", "Seated Cable Row", "Incline Bench Press",
                    "Dumbbell Fly", "Overhead Triceps Extension", "Hammer Curl", "Rear Delt Fly"
                ]),
                new("Legs C",
                [
                    "Step-Up", "Hip Thrust",
                    // Seated Leg Curl i Leg Extension su svaki jednom potrošeni na Legs A/B; treći
                    // put bi na tri treninga za noge nedeljno gurnuo kvadriceps ili zadnju
                    // ložu preko MRV (izmereno). Kao i kod Upper/Lower x3, mesto mora da
                    // popuni vežba za gornje telo.
                    //
                    // Ovde je to bio Straight-Arm Pulldown — jedina izolacija za leđa u celom
                    // šablonu, na danu za noge. Preseljena je na Upper A, a mesto je uzela
                    // vežba za biceps: ruke na danu za noge su uobičajen način da se iskoristi
                    // vreme koje nogama više ne treba.
                    "Dumbbell Curl", "Calf Raise", "Machine Crunch", "Cable Crunch"
                ])
            ],
            // Blok specijalizacije, ne stalan plan — vidi docs/features za obrazloženje i
            // ograničenja (nema istraživanja o optimalnoj dužini ovakvog bloka).
            "Ovo je blok specijalizacije za noge: kvadriceps, zadnja loža i gluteusi rade tri puta "
            + "nedeljno, gornje telo dva. Nema istraživanja o tome koliko ovakav blok treba da traje "
            + "— koristi ga privremeno (npr. jedan mezociklus), ne kao stalni plan, i vrati se na "
            + "uravnotežen šablon kad napredak u nogama uspori ili gornje telo počne da zaostaje.")
    ];

    public static IReadOnlyList<WorkoutTemplate> GetAll()
    {
        return Templates;
    }

    public static WorkoutTemplate? GetByKey(string templateKey)
    {
        return Templates.FirstOrDefault(template =>
            string.Equals(template.Key, templateKey, StringComparison.OrdinalIgnoreCase));
    }

}
