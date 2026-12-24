using System.Text.RegularExpressions;
using StrengthPlanner.Application.Templates;

namespace StrengthPlanner.Tests;

/// <summary>
/// Muscle groups, equipment and day names leave the server in English and the client writes them in Serbian from one
/// file. A name added to the catalogue without a row there would reach the screen in English, and nothing in the client
/// could notice: it shows an unknown value as it came. So the catalogue is compared with that file here.
///
/// Outside the working tree the file is not there and there is nothing to compare, as in
/// <see cref="GuideTemplateTableTests"/>.
/// </summary>
public class ClientLabelTests
{
    private const string LabelsPath = "strength-planner-web/src/app/shared/domain-labels.ts";

    private static HashSet<string>? TranslatedNames()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var path = Path.Combine(directory.FullName, LabelsPath);
            if (File.Exists(path))
            {
                return Regex.Matches(File.ReadAllText(path), @"^\s+\['([^']+)', '[^']+'\],", RegexOptions.Multiline)
                    .Select(match => match.Groups[1].Value)
                    .ToHashSet(StringComparer.Ordinal);
            }
        }

        return null;
    }

    [Fact]
    public void EveryMuscleGroupAndEquipment_HasASerbianName()
    {
        if (TranslatedNames() is not { } translated)
        {
            return;
        }

        var shown = ExerciseCatalog.MuscleGroupNames.Concat(ExerciseCatalog.Exercises.Select(exercise => exercise.Equipment));

        Assert.Empty(shown.Distinct().Where(name => !translated.Contains(name)));
    }

    /// <summary>
    /// The client turns "Day A" into "Dan A" and leaves the rest ("Upper A", "Push"), so a new kind of day name has to be
    /// decided on, not discovered on the screen.
    /// </summary>
    [Fact]
    public void BuiltInDayNames_AreOfTheKindsTheClientKnows()
    {
        var names = WorkoutTemplateCatalog.GetAll().SelectMany(template => template.Days).Select(day => day.Name).Distinct();

        Assert.All(names, name => Assert.Matches("^(Day|Upper|Lower|Push|Pull|Legs)( [A-Z])?$", name));
    }
}
