using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StrengthPlanner.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOneSessionExerciseSwap : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ReplacedExerciseId",
                table: "ExercisePlans",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ReplacedTargetWeightKg",
                table: "ExercisePlans",
                type: "numeric(6,2)",
                precision: 6,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExercisePlans_ReplacedExerciseId",
                table: "ExercisePlans",
                column: "ReplacedExerciseId");

            migrationBuilder.AddForeignKey(
                name: "FK_ExercisePlans_Exercises_ReplacedExerciseId",
                table: "ExercisePlans",
                column: "ReplacedExerciseId",
                principalTable: "Exercises",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ExercisePlans_Exercises_ReplacedExerciseId",
                table: "ExercisePlans");

            migrationBuilder.DropIndex(
                name: "IX_ExercisePlans_ReplacedExerciseId",
                table: "ExercisePlans");

            migrationBuilder.DropColumn(
                name: "ReplacedExerciseId",
                table: "ExercisePlans");

            migrationBuilder.DropColumn(
                name: "ReplacedTargetWeightKg",
                table: "ExercisePlans");
        }
    }
}
