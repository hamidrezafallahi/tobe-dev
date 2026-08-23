using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LanguageInstitute.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReuseSoftDeletedCatalogNames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Programs_Code",
                table: "Programs");

            migrationBuilder.DropIndex(
                name: "IX_Programs_Name",
                table: "Programs");

            migrationBuilder.DropIndex(
                name: "IX_Courses_ProgramId_Name",
                table: "Courses");

            migrationBuilder.CreateIndex(
                name: "IX_Programs_Code",
                table: "Programs",
                column: "Code",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Programs_Name",
                table: "Programs",
                column: "Name",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Courses_ProgramId_Name",
                table: "Courses",
                columns: new[] { "ProgramId", "Name" },
                unique: true,
                filter: "\"IsDeleted\" = false");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Programs_Code",
                table: "Programs");

            migrationBuilder.DropIndex(
                name: "IX_Programs_Name",
                table: "Programs");

            migrationBuilder.DropIndex(
                name: "IX_Courses_ProgramId_Name",
                table: "Courses");

            migrationBuilder.CreateIndex(
                name: "IX_Programs_Code",
                table: "Programs",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Programs_Name",
                table: "Programs",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Courses_ProgramId_Name",
                table: "Courses",
                columns: new[] { "ProgramId", "Name" },
                unique: true);
        }
    }
}
