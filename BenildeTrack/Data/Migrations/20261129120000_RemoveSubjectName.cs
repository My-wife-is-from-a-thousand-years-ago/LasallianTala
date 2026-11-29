using BenildeTrack.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BenildeTrack.Data.Migrations
{
    // Subjects are identified by their code (BUSPROC, DSTALGO...). The Name column held a mixed
    // "section | day | time | room" text, which broke 1NF (one value per column), so it is removed.
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261129120000_RemoveSubjectName")]
    public partial class RemoveSubjectName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // SQLite 3.35+ can drop a column in place, so no table rebuild is needed.
            migrationBuilder.Sql("ALTER TABLE \"Subjects\" DROP COLUMN \"Name\";");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Name",
                table: "Subjects",
                type: "TEXT",
                nullable: false,
                defaultValue: "");
        }
    }
}
