using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StrengthPlanner.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMaxSetsToExercisePlans : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Zatečeni planovi: 6 je bila granica za svaku vežbu kad su napravljeni. Sa EF-ovom nulom balansiranje
            // u bloku koji je u toku više nijednu vežbu ne bi moglo da podigne iznad propisa.
            migrationBuilder.AddColumn<int>(
                name: "MaxSets",
                table: "ExercisePlans",
                type: "integer",
                nullable: false,
                defaultValue: 6);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MaxSets",
                table: "ExercisePlans");
        }
    }
}
