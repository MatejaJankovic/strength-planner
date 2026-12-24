using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StrengthPlanner.Domain.Algorithms;
using StrengthPlanner.Domain.Entities;

namespace StrengthPlanner.Infrastructure.Persistence.Configurations;

public class SetLogConfiguration : IEntityTypeConfiguration<SetLog>
{
    public void Configure(EntityTypeBuilder<SetLog> builder)
    {
        builder.HasKey(sl => sl.Id);

        builder.Property(sl => sl.WeightKg).HasPrecision(6, 2);

        builder.Property(sl => sl.BodyweightLoadKg)
            .HasPrecision(6, 2)
            .HasDefaultValue(0m);

        builder.Property(sl => sl.IsFailure).HasDefaultValue(false);

        // Progresija računa da otkaz znači RIR 0; invarijanta se brani i u bazi,
        // a ne samo u servisu, jer o njoj zavisi smer korekcije opterećenja.
        builder.ToTable(table => table.HasCheckConstraint(
            "CK_SetLogs_FailureHasNoRir",
            "NOT \"IsFailure\" OR \"Rir\" = 0"));

        // Serija je ili u ponavljanjima ili u sekundama. Seriju na vreme procena maksimuma i tonaža preskaču zato
        // što su joj ponavljanja nula, pa mešan red ne sme da postoji. IS NOT NULL nije suvišno: poređenje sa NULL
        // daje NULL, a CHECK takav red propušta.
        builder.ToTable(table => table.HasCheckConstraint(
            "CK_SetLogs_RepsOrSeconds",
            "(\"Seconds\" IS NULL AND \"Reps\" > 0) OR "
            + $"(\"Seconds\" IS NOT NULL AND \"Seconds\" BETWEEN 1 AND {TrainingConstants.MaxHoldSeconds} "
            + "AND \"Reps\" = 0 AND \"Rir\" = 0 AND NOT \"IsFailure\")"));
    }
}
