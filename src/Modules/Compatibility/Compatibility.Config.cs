namespace Compatibility.Application;

// все веса и таблицы из тз лежат тут, чтобы их было легко менять
internal static class CompatibilityTables
{
    public const string Version = "1.0";
    public const string Disclaimer =
        "Это символическая модель для саморефлексии и разговора, а не научный прогноз и не вердикт. Решения об отношениях принимаете вы.";

    public const double CriticalCap = 72;

    public static readonly string[] SphereKeys = ["A", "E", "H", "G"];
    public static readonly double[] SphereWeights = [0.25, 0.30, 0.25, 0.20];

    public static readonly Dictionary<string, double> ModuleWeights = new()
    {
        ["matrix"] = 0.25,
        ["synastry"] = 0.22,
        ["composite"] = 0.10,
        ["pythagoras"] = 0.14,
        ["chinese"] = 0.09,
        ["numerology"] = 0.09,
        ["tarot"] = 0.05,
        ["moon_phase"] = 0.03,
        ["planetary_day"] = 0.03
    };

    public static readonly Dictionary<string, double[]> SphereDistribution = new()
    {
        ["matrix"] = [0.25, 0.30, 0.25, 0.20],
        ["synastry"] = [0.30, 0.30, 0.20, 0.20],
        ["composite"] = [0.25, 0.30, 0.25, 0.20],
        ["pythagoras"] = [0.15, 0.25, 0.40, 0.20],
        ["chinese"] = [0.20, 0.25, 0.25, 0.30],
        ["numerology"] = [0.15, 0.20, 0.25, 0.40],
        ["tarot"] = [0.25, 0.25, 0.20, 0.30],
        ["moon_phase"] = [0.15, 0.45, 0.20, 0.20],
        ["planetary_day"] = [0.20, 0.25, 0.25, 0.30]
    };

    public static readonly (double Min, string Label)[] Bands =
    [
        (80, "Высокая созвучность"),
        (65, "Хорошая совместимость"),
        (50, "Рабочая совместимость"),
        (35, "Зона роста"),
        (0, "Высокое напряжение")
    ];

    // марсельская нумерация: 8 — справедливость, 11 — сила, 22 — шут
    public static readonly Dictionary<int, string> ArcanaNames = new()
    {
        [1] = "Маг", [2] = "Верховная Жрица", [3] = "Императрица", [4] = "Император",
        [5] = "Иерофант", [6] = "Влюблённые", [7] = "Колесница", [8] = "Справедливость",
        [9] = "Отшельник", [10] = "Колесо Фортуны", [11] = "Сила", [12] = "Повешенный",
        [13] = "Смерть", [14] = "Умеренность", [15] = "Дьявол", [16] = "Башня",
        [17] = "Звезда", [18] = "Луна", [19] = "Солнце", [20] = "Суд", [21] = "Мир", [22] = "Шут"
    };

    public static readonly Dictionary<int, double[]> ArcanaProfiles = new()
    {
        [1] = [85, 60, 70, 80], [2] = [65, 75, 55, 75], [3] = [85, 90, 80, 75],
        [4] = [65, 55, 90, 75], [5] = [55, 65, 85, 75], [6] = [95, 85, 65, 75],
        [7] = [80, 55, 75, 80], [8] = [60, 65, 85, 80], [9] = [45, 60, 65, 85],
        [10] = [75, 55, 55, 70], [11] = [80, 75, 70, 80], [12] = [45, 55, 45, 75],
        [13] = [55, 45, 50, 85], [14] = [65, 80, 75, 85], [15] = [90, 45, 55, 40],
        [16] = [60, 35, 35, 65], [17] = [80, 85, 60, 85], [18] = [65, 55, 50, 65],
        [19] = [95, 90, 80, 90], [20] = [65, 70, 65, 85], [21] = [80, 80, 85, 90],
        [22] = [75, 60, 45, 80]
    };

    public static readonly (string Position, double Weight)[] MatrixCoupleWeights =
    [
        ("E_pair", 0.24), ("A_pair", 0.08), ("B_pair", 0.07), ("C_pair", 0.09), ("D_pair", 0.09),
        ("AB_pair", 0.02), ("BC_pair", 0.02), ("CD_pair", 0.02), ("DA_pair", 0.02),
        ("bal_pair", 0.09), ("D_in_pair", 0.06), ("heart_pair", 0.08),
        ("C_in_pair", 0.06), ("money_mid_pair", 0.06)
    ];

    public static readonly (string Position, double Weight)[] MatrixPersonalWeights =
    [
        ("E", 0.30), ("heart", 0.15), ("D", 0.15), ("A", 0.10),
        ("B", 0.10), ("C", 0.10), ("C_in", 0.10)
    ];

    // синастрия
    public static readonly (string Name, double Weight)[] NatalBodyWeights =
    [
        ("Sun", 3.00), ("Moon", 3.00), ("Venus", 2.50), ("Mars", 2.00), ("Asc", 2.00),
        ("Mercury", 1.50), ("Jupiter", 1.50), ("Saturn", 1.50), ("MC", 1.50),
        ("Pluto", 1.50), ("Neptune", 1.00), ("Uranus", 0.75)
    ];

    public static readonly string[] CompositeBodies = ["Sun", "Moon", "Mercury", "Venus", "Mars", "Jupiter", "Saturn", "Asc", "MC"];

    public sealed record AspectDef(string Name, string Ru, double Angle, double Orb, double LuminaryOrb,
        double ToneE, double ToneANormal, double ToneAChemical, int Priority);

    public static readonly AspectDef[] Aspects =
    [
        new("trine", "трин", 120, 7, 9, 4.5, 4.5, 4.5, 5),
        new("sextile", "секстиль", 60, 5, 7, 3.0, 3.0, 3.0, 4),
        new("conjunction", "соединение", 0, 8, 10, 2.0, 2.0, 3.0, 3),
        new("square", "квадрат", 90, 7, 9, -4.5, -1.0, 2.0, 2),
        new("opposition", "оппозиция", 180, 8, 10, -3.0, -1.0, 1.5, 1)
    ];

    public static string PairKey(string a, string b) =>
        string.CompareOrdinal(a, b) <= 0 ? $"{a}|{b}" : $"{b}|{a}";

    public sealed record PairInfo(double Weight, double[] Affinity);

    public static readonly Dictionary<string, PairInfo> SynastryPairs = new()
    {
        [PairKey("Sun", "Moon")] = new(3.0, [0.15, 0.35, 0.25, 0.25]),
        [PairKey("Venus", "Mars")] = new(3.0, [0.70, 0.20, 0.05, 0.05]),
        [PairKey("Moon", "Venus")] = new(2.0, [0.20, 0.55, 0.20, 0.05]),
        [PairKey("Sun", "Venus")] = new(2.0, [0.35, 0.30, 0.20, 0.15]),
        [PairKey("Moon", "Moon")] = new(2.0, [0.05, 0.65, 0.20, 0.10]),
        [PairKey("Sun", "Asc")] = new(2.0, [0.30, 0.25, 0.15, 0.30]),
        [PairKey("Moon", "Asc")] = new(2.0, [0.15, 0.50, 0.20, 0.15]),
        [PairKey("Venus", "Asc")] = new(1.5, [0.55, 0.25, 0.10, 0.10]),
        [PairKey("Mars", "Asc")] = new(1.5, [0.50, 0.15, 0.10, 0.25]),
        [PairKey("Sun", "Sun")] = new(1.5, [0.15, 0.20, 0.30, 0.35]),
        [PairKey("Moon", "Mars")] = new(1.5, [0.40, 0.35, 0.10, 0.15]),
        [PairKey("Venus", "Saturn")] = new(1.5, [0.15, 0.25, 0.45, 0.15]),
        [PairKey("Moon", "Saturn")] = new(1.2, [0.05, 0.50, 0.35, 0.10]),
        [PairKey("Sun", "Mars")] = new(1.2, [0.40, 0.20, 0.15, 0.25]),
        [PairKey("Venus", "Jupiter")] = new(1.0, [0.30, 0.30, 0.20, 0.20]),
        [PairKey("Mars", "Mars")] = new(1.0, [0.50, 0.15, 0.10, 0.25]),
        [PairKey("Venus", "Venus")] = new(1.0, [0.30, 0.35, 0.15, 0.20]),
        [PairKey("Mercury", "Mercury")] = new(1.0, [0.05, 0.25, 0.20, 0.50]),
        [PairKey("Sun", "Saturn")] = new(1.0, [0.05, 0.20, 0.50, 0.25]),
        [PairKey("Moon", "Mercury")] = new(0.8, [0.05, 0.45, 0.15, 0.35]),
        [PairKey("Sun", "Jupiter")] = new(0.8, [0.15, 0.20, 0.25, 0.40]),
        [PairKey("Moon", "Jupiter")] = new(0.8, [0.10, 0.40, 0.20, 0.30]),
        [PairKey("Venus", "Pluto")] = new(1.0, [0.55, 0.25, 0.05, 0.15]),
        [PairKey("Mars", "Pluto")] = new(1.0, [0.50, 0.15, 0.05, 0.30]),
        [PairKey("Venus", "Neptune")] = new(1.0, [0.50, 0.25, 0.05, 0.20]),
        [PairKey("Venus", "Uranus")] = new(0.8, [0.50, 0.15, 0.05, 0.30])
    };

    public static readonly PairInfo FallbackSynastryPair = new(0.3, [0.25, 0.25, 0.25, 0.25]);

    public static PairInfo Pair(string a, string b) =>
        SynastryPairs.TryGetValue(PairKey(a, b), out var info) ? info : FallbackSynastryPair;

    public static readonly HashSet<string> ChemicalPairs =
    [
        PairKey("Venus", "Mars"), PairKey("Mars", "Mars"), PairKey("Venus", "Asc"),
        PairKey("Mars", "Asc"), PairKey("Sun", "Mars"), PairKey("Moon", "Mars"),
        PairKey("Venus", "Pluto"), PairKey("Mars", "Pluto"), PairKey("Venus", "Uranus")
    ];

    public sealed record ToneOverride(string Pair, string Aspect, int Sphere, double Value);

    public static readonly ToneOverride[] SynastryOverrides =
    [
        new(PairKey("Sun", "Moon"), "conjunction", 1, 5.0),
        new(PairKey("Sun", "Moon"), "conjunction", 3, 4.0),
        new(PairKey("Sun", "Moon"), "trine", 1, 6.0),
        new(PairKey("Sun", "Moon"), "trine", 3, 5.0),
        new(PairKey("Venus", "Mars"), "conjunction", 0, 5.0),
        new(PairKey("Venus", "Mars"), "trine", 0, 5.0),
        new(PairKey("Venus", "Mars"), "opposition", 0, 4.0),
        new(PairKey("Moon", "Saturn"), "conjunction", 1, -4.0),
        new(PairKey("Sun", "Saturn"), "square", 2, -4.0)
    ];

    public sealed record OverlayRule(string Body, int[] Houses, int Sphere, double Value, string Note);

    public static readonly OverlayRule[] OverlayRules =
    [
        new("Venus", [5, 7, 8], 0, 1.5, "сильное влечение"),
        new("Mars", [5, 7, 8], 0, 1.5, "яркое притяжение"),
        new("Sun", [7], 0, 1.0, "ощущение партнёрства"),
        new("Moon", [4, 7], 1, 1.5, "эмоциональная близость"),
        new("Venus", [4], 2, 1.0, "уют и забота в быту"),
        new("Moon", [4], 2, 1.0, "домашнее тепло"),
        new("Venus", [2, 10], 2, 1.0, "общие ценности и достаток"),
        new("Moon", [2, 10], 2, 1.0, "общие ценности и достаток"),
        new("Saturn", [7, 10], 2, 1.0, "надёжность и обязательства"),
        new("Jupiter", [9, 10], 3, 1.0, "поддержка роста и смыслов"),
        new("Sun", [9, 10], 3, 1.0, "поддержка роста и смыслов"),
        new("Mercury", [3, 7], 3, 1.0, "живой обмен мыслями")
    ];

    // квадрат пифагора
    public static readonly double[] PythagorasCellWeights = [2.00, 2.00, 0.75, 1.00, 1.50, 1.00, 0.75, 1.00, 1.00];

    public static readonly (string Name, int[] Cells, double Weight)[] PythagorasLines =
    [
        ("L_goal", [1, 4, 7], 1.5),
        ("L_family", [2, 5, 8], 1.5),
        ("L_habits", [3, 6, 9], 1.5),
        ("L_self", [1, 2, 3], 1.0),
        ("L_house", [4, 5, 6], 1.5),
        ("L_talent", [7, 8, 9], 0.3),
        ("L_spirit", [1, 5, 9], 0.6),
        ("L_temper", [3, 5, 7], 0.6)
    ];

    // китайский год
    public static readonly string[] ChineseAnimals =
        ["Крыса", "Бык", "Тигр", "Кролик", "Дракон", "Змея", "Лошадь", "Коза", "Обезьяна", "Петух", "Собака", "Свинья"];

    public static readonly string[] ChineseElements = ["Wood", "Fire", "Earth", "Metal", "Water"];

    // нумерология
    public static readonly int[,] NumerologyTable =
    {
        {65, 80, 90, 50, 85, 55, 70, 75, 80},
        {80, 70, 85, 80, 45, 95, 60, 70, 75},
        {90, 85, 75, 40, 90, 85, 65, 50, 95},
        {50, 80, 40, 70, 35, 85, 75, 90, 45},
        {85, 45, 90, 35, 65, 40, 80, 60, 85},
        {55, 95, 85, 85, 40, 80, 50, 70, 90},
        {70, 60, 65, 75, 80, 50, 75, 55, 70},
        {75, 70, 50, 90, 60, 70, 55, 65, 50},
        {80, 75, 95, 45, 85, 90, 70, 50, 75}
    };

    // фаза луны и планетарный день
    public static readonly string[] MoonPhases =
        ["Новолуние", "Растущий серп", "Первая четверть", "Растущая Луна", "Полнолуние", "Убывающая Луна", "Последняя четверть", "Убывающий серп"];

    public static readonly int[] MoonPhaseScores = [85, 75, 58, 68, 80];

    public static readonly string[] WeekdayPlanets = ["Sun", "Moon", "Mars", "Mercury", "Jupiter", "Venus", "Saturn"];

    public static readonly Dictionary<string, int> PlanetaryDayScores = new()
    {
        ["Sun"] = 0, ["Moon"] = 1, ["Mars"] = 2, ["Mercury"] = 3, ["Jupiter"] = 4, ["Venus"] = 5, ["Saturn"] = 6
    };

    public static readonly int[,] PlanetaryDayTable =
    {
        {80, 95, 70, 85, 90, 80, 55},
        {95, 85, 65, 80, 85, 90, 60},
        {70, 65, 60, 70, 75, 88, 45},
        {85, 80, 70, 85, 85, 80, 65},
        {90, 85, 75, 85, 90, 90, 60},
        {80, 90, 88, 80, 90, 90, 65},
        {55, 60, 45, 65, 60, 65, 55}
    };

    public static readonly Dictionary<char, int> LetterValues = BuildLetterValues();

    private static Dictionary<char, int> BuildLetterValues()
    {
        var map = new Dictionary<char, int>();
        void Add(int value, string ru, string lat)
        {
            foreach (var c in ru) map[c] = value;
            foreach (var c in lat) map[c] = value;
        }
        Add(1, "АИСЪ", "AJS");
        Add(2, "БЙТЫ", "BKT");
        Add(3, "ВКУЬ", "CLU");
        Add(4, "ГЛФЭ", "DMV");
        Add(5, "ДМХЮ", "ENW");
        Add(6, "ЕНЦЯ", "FOX");
        Add(7, "ЁОЧ", "GPY");
        Add(8, "ЖПШ", "HQZ");
        Add(9, "ЗРЩ", "IR");
        return map;
    }

    public static readonly HashSet<char> Vowels =
        ['А', 'Е', 'Ё', 'И', 'О', 'У', 'Ы', 'Э', 'Ю', 'Я', 'A', 'E', 'I', 'O', 'U', 'Y'];
}
