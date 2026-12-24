using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StrengthPlanner.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTimedExercises : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "SecondsMax",
                table: "UserWorkoutTemplateExercises",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SecondsMin",
                table: "UserWorkoutTemplateExercises",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Seconds",
                table: "SetLogs",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SecondsMax",
                table: "ExercisePlans",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SecondsMin",
                table: "ExercisePlans",
                type: "integer",
                nullable: true);

            // Plank iz kataloga postaje vežba na vreme. Katalog bi mu tip poravnao i sam pri pokretanju, ali planovi
            // i šabloni ispod moraju da se prevedu u istom koraku: do tada bi vežba na vreme imala propis u
            // ponavljanjima.
            migrationBuilder.Sql(
                """
                UPDATE "Exercises" SET "Type" = 'Timed' WHERE "Name" = 'Plank' AND NOT "IsCustom";
                """);

            // Prevode se samo treninzi koji nisu počeli. Započet se završava u jedinici u kojoj je počet, a završeni i
            // preskočeni su istorija. Predložena težina se briše, jer je izvedena iz ponavljanja. Broj serija ostaje.
            // Vežba koju je plank zamenio samo za danas vraća se na to mesto, pa ono ostaje u ponavljanjima.
            migrationBuilder.Sql(
                """
                UPDATE "ExercisePlans" AS plan
                SET "SecondsMin" = 30, "SecondsMax" = 60,
                    "RepRangeMin" = 0, "RepRangeMax" = 0,
                    "BaseRepRangeMin" = 0, "BaseRepRangeMax" = 0,
                    "TargetRir" = 0, "TargetWeightKg" = NULL
                FROM "Exercises" AS exercise, "WorkoutSessions" AS session
                WHERE exercise."Id" = plan."ExerciseId"
                  AND session."Id" = plan."WorkoutSessionId"
                  AND exercise."Type" = 'Timed'
                  AND session."Status" = 'Planned'
                  AND plan."ReplacedExerciseId" IS NULL
                  AND NOT EXISTS (SELECT 1 FROM "SetLogs" AS log WHERE log."ExercisePlanId" = plan."Id");
                """);

            migrationBuilder.Sql(
                """
                UPDATE "UserWorkoutTemplateExercises" AS entry
                SET "SecondsMin" = 30, "SecondsMax" = 60, "RepRangeMin" = 0, "RepRangeMax" = 0
                FROM "Exercises" AS exercise
                WHERE exercise."Id" = entry."ExerciseId" AND exercise."Type" = 'Timed';
                """);

            migrationBuilder.AddCheckConstraint(
                name: "CK_UserWorkoutTemplateExercises_RepsOrSeconds",
                table: "UserWorkoutTemplateExercises",
                sql: "(\"SecondsMin\" IS NULL AND \"SecondsMax\" IS NULL AND \"RepRangeMin\" > 0) OR (\"SecondsMin\" IS NOT NULL AND \"SecondsMax\" IS NOT NULL AND \"SecondsMin\" > 0 AND \"SecondsMax\" >= \"SecondsMin\" AND \"RepRangeMin\" = 0 AND \"RepRangeMax\" = 0)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_SetLogs_RepsOrSeconds",
                table: "SetLogs",
                sql: "(\"Seconds\" IS NULL AND \"Reps\" > 0) OR (\"Seconds\" IS NOT NULL AND \"Seconds\" BETWEEN 1 AND 600 AND \"Reps\" = 0 AND \"Rir\" = 0 AND NOT \"IsFailure\")");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ExercisePlans_RepsOrSeconds",
                table: "ExercisePlans",
                sql: "(\"SecondsMin\" IS NULL AND \"SecondsMax\" IS NULL AND \"RepRangeMin\" > 0) OR (\"SecondsMin\" IS NOT NULL AND \"SecondsMax\" IS NOT NULL AND \"SecondsMin\" > 0 AND \"SecondsMax\" >= \"SecondsMin\" AND \"RepRangeMin\" = 0 AND \"RepRangeMax\" = 0 AND \"BaseRepRangeMin\" = 0 AND \"BaseRepRangeMax\" = 0 AND \"TargetRir\" = 0)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Serija u sekundama nema oblik u ponavljanjima, pa se povratak odbija umesto da se upisano obriše.
            migrationBuilder.Sql(
                """
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM "SetLogs" WHERE "Seconds" IS NOT NULL) THEN
                        RAISE EXCEPTION 'Postoje serije upisane u sekundama; povratak bi ih izgubio.';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_UserWorkoutTemplateExercises_RepsOrSeconds",
                table: "UserWorkoutTemplateExercises");

            migrationBuilder.DropCheckConstraint(
                name: "CK_SetLogs_RepsOrSeconds",
                table: "SetLogs");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ExercisePlans_RepsOrSeconds",
                table: "ExercisePlans");

            // Raniji propis nije sačuvan. Vraća se opseg izolacije, a RIR se čita sa ostalih vežbi treninga, jer je u
            // bloku isti za sve.
            migrationBuilder.Sql(
                """
                UPDATE "ExercisePlans" AS plan
                SET "RepRangeMin" = 10, "RepRangeMax" = 20, "BaseRepRangeMin" = 10, "BaseRepRangeMax" = 20,
                    "TargetRir" = COALESCE((
                        SELECT MAX(other."TargetRir") FROM "ExercisePlans" AS other
                        WHERE other."WorkoutSessionId" = plan."WorkoutSessionId" AND other."SecondsMin" IS NULL), 2)
                WHERE plan."SecondsMin" IS NOT NULL;

                UPDATE "UserWorkoutTemplateExercises"
                SET "RepRangeMin" = 10, "RepRangeMax" = 20
                WHERE "SecondsMin" IS NOT NULL;

                UPDATE "Exercises" SET "Type" = 'Isolation' WHERE "Type" = 'Timed';
                """);

            migrationBuilder.DropColumn(
                name: "SecondsMax",
                table: "UserWorkoutTemplateExercises");

            migrationBuilder.DropColumn(
                name: "SecondsMin",
                table: "UserWorkoutTemplateExercises");

            migrationBuilder.DropColumn(
                name: "Seconds",
                table: "SetLogs");

            migrationBuilder.DropColumn(
                name: "SecondsMax",
                table: "ExercisePlans");

            migrationBuilder.DropColumn(
                name: "SecondsMin",
                table: "ExercisePlans");
        }
    }
}
