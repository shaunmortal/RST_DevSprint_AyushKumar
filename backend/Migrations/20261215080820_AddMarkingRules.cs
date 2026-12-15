using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExamSphere.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddMarkingRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "UnansweredPenalty",
                table: "Examinations",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "WrongAnswerPenalty",
                table: "Examinations",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "UnansweredPenalty",
                table: "Examinations");

            migrationBuilder.DropColumn(
                name: "WrongAnswerPenalty",
                table: "Examinations");
        }
    }
}
