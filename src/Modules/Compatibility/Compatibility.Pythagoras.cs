using Compatibility.Contracts;

namespace Compatibility.Application;

internal sealed record PythagorasPerson(int Day, int Month, int Year, int N1, int N2, int N3, int N4, int[] Counts)
{
    public int this[int cell] => Counts[cell];
    public int[] Cells() => Counts[1..10];
}

internal static class PythagorasModule
{
    public static PythagorasPerson Analyze(DateOnly date)
    {
        var day = date.Day;
        var month = date.Month;
        var year = date.Year;
        var n1 = CompatibilityMath.SumDigits(day) + CompatibilityMath.SumDigits(month) + CompatibilityMath.SumDigits(year);
        var n2 = CompatibilityMath.SumDigits(n1); // не сворачиваем дальше, 11 остаётся 11
        var firstDigit = day;
        while (firstDigit >= 10) firstDigit /= 10;
        var n3 = n1 - 2 * firstDigit;
        var n4 = CompatibilityMath.SumDigits(n3);
        var counts = new int[10];
        void Add(int number)
        {
            number = Math.Abs(number);
            while (number > 0)
            {
                var digit = number % 10;
                if (digit != 0) counts[digit]++;
                number /= 10;
            }
        }
        Add(day); Add(month); Add(year);
        Add(n1); Add(n2); Add(n3); Add(n4);
        return new PythagorasPerson(day, month, year, n1, n2, n3, n4, counts);
    }

    private static double CellScore(int cell, int a, int b)
    {
        if (a == 0 && b == 0) return 35;
        if (a == 0 || b == 0) return 78;
        if (cell == 5)
        {
            var diff = Math.Abs(a - b);
            return diff <= 1 ? 95 : diff == 2 ? 65 : 40;
        }
        if (cell is 1 or 2)
        {
            if (a >= 3 && b >= 3) return 50;
            return Math.Abs(a - b) <= 1 ? 88 : 82;
        }
        if (a >= 3 && b >= 3) return 75;
        return Math.Abs(a - b) <= 1 ? 92 : 82;
    }

    private static int LineSum(PythagorasPerson p, int[] cells) => cells.Sum(c => p[c]);

    private static int Sign(int value) => Math.Sign(value);

    private static double LineScore(string name, PythagorasPerson a, PythagorasPerson b)
    {
        var line = CompatibilityTables.PythagorasLines.First(l => l.Name == name);
        var x = LineSum(a, line.Cells);
        var y = LineSum(b, line.Cells);
        var diff = Math.Abs(x - y);
        return name switch
        {
            "L_goal" => x + y <= 1 ? 40
                : (x >= 3 || y >= 3) && diff >= 2 ? 90
                : x >= 4 && y >= 4 && diff <= 1 ? 70
                : 75,
            "L_family" => x >= 4 && y >= 4 ? 95 : x >= 4 || y >= 4 ? 70 : 45,
            "L_habits" => diff <= 2 ? 90 : diff <= 4 ? 65 : 40,
            "L_self" => diff <= 1 ? 90 : diff <= 3 ? 70 : 50,
            "L_house" => x + y <= 1 ? 45 : x >= 3 || y >= 3 ? 85 : 70,
            "L_talent" => diff <= 1 ? 85 : diff <= 3 ? 75 : 60,
            "L_temper" => diff <= 2 ? 90 : diff <= 4 ? 65 : 40,
            "L_spirit" => SpiritScore(a, b),
            _ => 0
        };
    }

    private static double SpiritScore(PythagorasPerson a, PythagorasPerson b)
    {
        int Sum(PythagorasPerson p, string line) =>
            LineSum(p, CompatibilityTables.PythagorasLines.First(l => l.Name == line).Cells);
        var signA = Sign(Sum(a, "L_spirit") - Sum(a, "L_temper"));
        var signB = Sign(Sum(b, "L_spirit") - Sum(b, "L_temper"));
        if (signA == signB) return 90;
        if (signA * signB == -1) return 55;
        return 70;
    }

    public static ModuleResult Compute(PersonData personA, PersonData personB)
    {
        var a = Analyze(personA.BirthDate);
        var b = Analyze(personB.BirthDate);

        var cellsScore = 0.0;
        for (var cell = 1; cell <= 9; cell++)
            cellsScore += CompatibilityTables.PythagorasCellWeights[cell - 1] * CellScore(cell, a[cell], b[cell]);
        cellsScore /= 11.0;

        var linesScore = 0.0;
        var lineDetails = new Dictionary<string, object?>();
        var totalWeight = 0.0;
        foreach (var (name, _, weight) in CompatibilityTables.PythagorasLines)
        {
            var value = LineScore(name, a, b);
            linesScore += weight * value;
            totalWeight += weight;
            lineDetails[name] = value;
        }
        linesScore /= totalWeight;

        var score = CompatibilityMath.Clamp(0.65 * cellsScore + 0.35 * linesScore, 0, 100);
        var flags = new List<CompatibilityFlagDto>();
        if (a[1] >= 4 && b[1] >= 4)
            flags.Add(new("warning", "pythagoras.two_leaders", "Два сильных характера: риск борьбы за первенство"));
        if (a[2] >= 4 && b[2] >= 4)
            flags.Add(new("warning", "pythagoras.two_donors", "Два донора энергии: возможна взаимная усталость"));
        if (a[5] == 0 && b[5] == 0)
            flags.Add(new("warning", "pythagoras.no_logic", "Планирование стоит освоить вместе"));

        string noteAToB;
        string noteBToA;
        if (a[1] != b[1])
        {
            if (a[1] > b[1])
            {
                noteAToB = $"{personA.Who}: больше воли по ячейке 1 — скорее ведёт в решениях";
                noteBToA = $"{personB.Who}: больше опирается на волю партнёра";
            }
            else
            {
                noteAToB = $"{personA.Who}: больше опирается на волю партнёра";
                noteBToA = $"{personB.Who}: больше воли по ячейке 1 — скорее ведёт в решениях";
            }
        }
        else if (a[2] != b[2])
        {
            if (a[2] > b[2])
            {
                noteAToB = $"{personA.Who}: больше энергии по ячейке 2 — активнее задаёт темп";
                noteBToA = $"{personB.Who}: поддерживает темп партнёра";
            }
            else
            {
                noteAToB = $"{personA.Who}: поддерживает темп партнёра";
                noteBToA = $"{personB.Who}: больше энергии по ячейке 2 — активнее задаёт темп";
            }
        }
        else
        {
            noteAToB = "По квадрату Пифагора явного ведущего нет: силы примерно равны";
            noteBToA = noteAToB;
        }

        var asymmetry = new CompatibilityAsymmetryDto(
            new(null, [noteAToB]),
            new(null, [noteBToA]));

        var details = new Dictionary<string, object?>
        {
            ["cells_score"] = CompatibilityMath.Round4(cellsScore),
            ["lines_score"] = CompatibilityMath.Round4(linesScore),
            ["line_scores"] = lineDetails,
            ["a"] = new Dictionary<string, object?>
            {
                ["working_numbers"] = new[] { a.N1, a.N2, a.N3, a.N4 },
                ["cells"] = a.Cells()
            },
            ["b"] = new Dictionary<string, object?>
            {
                ["working_numbers"] = new[] { b.N1, b.N2, b.N3, b.N4 },
                ["cells"] = b.Cells()
            }
        };

        return new ModuleResult(
            "pythagoras",
            CompatibilityMath.Round1(score),
            1.0,
            $"Клетки {CompatibilityMath.Round1(cellsScore)}, линии {CompatibilityMath.Round1(linesScore)}.",
            details,
            flags.ToArray(),
            asymmetry);
    }
}
