using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StrengthPlanner.Domain.Entities;

namespace StrengthPlanner.Infrastructure.Persistence.Configurations;

public class ExercisePlanConfiguration : IEntityTypeConfiguration<ExercisePlan>
{
    public void Configure(EntityTypeBuilder<ExercisePlan> builder)
    {
        builder.HasKey(ep => ep.Id);

        // Preporučeno opterećenje koje puni algoritam.
        builder.Property(ep => ep.TargetWeightKg).HasPrecision(6, 2);
        builder.Property(ep => ep.ReplacedTargetWeightKg).HasPrecision(6, 2);

        // Zamena samo za ovaj trening pamti vežbu koju je zamenila. Kao i glavna veza ka vežbi, ne briše
        // se kaskadno: vežba sa planovima se ne briše.
        builder.HasOne(ep => ep.ReplacedExercise)
            .WithMany()
            .HasForeignKey(ep => ep.ReplacedExerciseId)
            .OnDelete(DeleteBehavior.Restrict);

        // Propis je ili u ponavljanjima ili u sekundama (vidi SetLogConfiguration).
        builder.ToTable(table => table.HasCheckConstraint(
            "CK_ExercisePlans_RepsOrSeconds",
            "(\"SecondsMin\" IS NULL AND \"SecondsMax\" IS NULL AND \"RepRangeMin\" > 0) OR "
            + "(\"SecondsMin\" IS NOT NULL AND \"SecondsMax\" IS NOT NULL "
            + "AND \"SecondsMin\" > 0 AND \"SecondsMax\" >= \"SecondsMin\" "
            + "AND \"RepRangeMin\" = 0 AND \"RepRangeMax\" = 0 "
            + "AND \"BaseRepRangeMin\" = 0 AND \"BaseRepRangeMax\" = 0 AND \"TargetRir\" = 0)"));

        // Kaskadni lanac: ExercisePlans -> SetLogs.
        builder.HasMany(ep => ep.SetLogs)
            .WithOne(sl => sl.ExercisePlan)
            .HasForeignKey(sl => sl.ExercisePlanId)
            .OnDelete(DeleteBehavior.Cascade);

        // Veza ka Exercise je konfigurisana u ExerciseConfiguration (OnDelete = Restrict).
    }
}
