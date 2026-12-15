using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ExamSphere.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddExaminerActions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ExaminerId",
                table: "ExamActivityLogs",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ExamActivityLogs_ExaminerId",
                table: "ExamActivityLogs",
                column: "ExaminerId");

            migrationBuilder.AddForeignKey(
                name: "FK_ExamActivityLogs_Users_ExaminerId",
                table: "ExamActivityLogs",
                column: "ExaminerId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ExamActivityLogs_Users_ExaminerId",
                table: "ExamActivityLogs");

            migrationBuilder.DropIndex(
                name: "IX_ExamActivityLogs_ExaminerId",
                table: "ExamActivityLogs");

            migrationBuilder.DropColumn(
                name: "ExaminerId",
                table: "ExamActivityLogs");
        }
    }
}
