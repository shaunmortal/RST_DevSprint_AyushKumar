using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExamSphere.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddReviewMarksAndShuffling : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "MarkedForReview",
                table: "StudentAnswers",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ShuffleOptions",
                table: "Examinations",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ShuffleQuestions",
                table: "Examinations",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<long>(
                name: "ShuffleSeed",
                table: "ExamAttempts",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MarkedForReview",
                table: "StudentAnswers");

            migrationBuilder.DropColumn(
                name: "ShuffleOptions",
                table: "Examinations");

            migrationBuilder.DropColumn(
                name: "ShuffleQuestions",
                table: "Examinations");

            migrationBuilder.DropColumn(
                name: "ShuffleSeed",
                table: "ExamAttempts");
        }
    }
}
