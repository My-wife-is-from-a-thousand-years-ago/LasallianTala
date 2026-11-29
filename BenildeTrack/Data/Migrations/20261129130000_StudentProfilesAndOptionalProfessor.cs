using BenildeTrack.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BenildeTrack.Data.Migrations
{
    // 1. Students' course moves from AspNetUsers to a new StudentProfiles table (no blank course for staff: 3NF).
    // 2. Subjects.ProfessorId becomes optional, so a subject stays on record when its professor is removed.
    // SQLite cannot drop a foreign-key column or change a column to NULL in place, so both tables are rebuilt
    // with SQLite's documented steps. Foreign keys must be off while a table is rebuilt (otherwise dropping the
    // old table would cascade-delete every row that points at it), and that setting only works outside a
    // transaction, hence suppressTransaction. The SQL runs in its own BEGIN/COMMIT.
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261129130000_StudentProfilesAndOptionalProfessor")]
    public partial class StudentProfilesAndOptionalProfessor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                PRAGMA foreign_keys = 0;
                BEGIN;

                -- 1. Course moves to its own table: only students have a row here, so no blank courses anywhere.
                CREATE TABLE "StudentProfiles" (
                    "UserId" TEXT NOT NULL CONSTRAINT "PK_StudentProfiles" PRIMARY KEY,
                    "CourseId" INTEGER NOT NULL,
                    CONSTRAINT "FK_StudentProfiles_AspNetUsers_UserId" FOREIGN KEY ("UserId") REFERENCES "AspNetUsers" ("Id") ON DELETE CASCADE,
                    CONSTRAINT "FK_StudentProfiles_Courses_CourseId" FOREIGN KEY ("CourseId") REFERENCES "Courses" ("Id") ON DELETE RESTRICT
                );
                CREATE INDEX "IX_StudentProfiles_CourseId" ON "StudentProfiles" ("CourseId");
                INSERT INTO "StudentProfiles" ("UserId", "CourseId")
                    SELECT u."Id", u."CourseId" FROM "AspNetUsers" u
                    WHERE u."CourseId" IS NOT NULL
                      AND u."Id" IN (SELECT ur."UserId" FROM "AspNetUserRoles" ur
                                     JOIN "AspNetRoles" r ON r."Id" = ur."RoleId" WHERE r."Name" = 'Student');

                -- 2. Rebuild AspNetUsers without CourseId (SQLite cannot drop a foreign-key column in place).
                CREATE TABLE "ef_temp_AspNetUsers" (
                    "Id" TEXT NOT NULL CONSTRAINT "PK_AspNetUsers" PRIMARY KEY,
                    "FullName" TEXT NOT NULL,
                    "UserName" TEXT NULL,
                    "NormalizedUserName" TEXT NULL,
                    "Email" TEXT NULL,
                    "NormalizedEmail" TEXT NULL,
                    "EmailConfirmed" INTEGER NOT NULL,
                    "PasswordHash" TEXT NULL,
                    "SecurityStamp" TEXT NULL,
                    "ConcurrencyStamp" TEXT NULL,
                    "PhoneNumber" TEXT NULL,
                    "PhoneNumberConfirmed" INTEGER NOT NULL,
                    "TwoFactorEnabled" INTEGER NOT NULL,
                    "LockoutEnd" TEXT NULL,
                    "LockoutEnabled" INTEGER NOT NULL,
                    "AccessFailedCount" INTEGER NOT NULL
                );
                INSERT INTO "ef_temp_AspNetUsers" ("Id", "FullName", "UserName", "NormalizedUserName", "Email", "NormalizedEmail",
                    "EmailConfirmed", "PasswordHash", "SecurityStamp", "ConcurrencyStamp", "PhoneNumber", "PhoneNumberConfirmed",
                    "TwoFactorEnabled", "LockoutEnd", "LockoutEnabled", "AccessFailedCount")
                SELECT "Id", "FullName", "UserName", "NormalizedUserName", "Email", "NormalizedEmail",
                    "EmailConfirmed", "PasswordHash", "SecurityStamp", "ConcurrencyStamp", "PhoneNumber", "PhoneNumberConfirmed",
                    "TwoFactorEnabled", "LockoutEnd", "LockoutEnabled", "AccessFailedCount"
                FROM "AspNetUsers";
                DROP TABLE "AspNetUsers";
                ALTER TABLE "ef_temp_AspNetUsers" RENAME TO "AspNetUsers";
                CREATE INDEX "EmailIndex" ON "AspNetUsers" ("NormalizedEmail");
                CREATE UNIQUE INDEX "UserNameIndex" ON "AspNetUsers" ("NormalizedUserName");

                -- 3. Rebuild Subjects so a subject can exist without a professor (kept on record when a professor leaves).
                CREATE TABLE "ef_temp_Subjects" (
                    "Id" INTEGER NOT NULL CONSTRAINT "PK_Subjects" PRIMARY KEY AUTOINCREMENT,
                    "Code" TEXT NOT NULL,
                    "MaxPoints" INTEGER NOT NULL,
                    "CourseId" INTEGER NOT NULL,
                    "ProfessorId" TEXT NULL,
                    CONSTRAINT "FK_Subjects_AspNetUsers_ProfessorId" FOREIGN KEY ("ProfessorId") REFERENCES "AspNetUsers" ("Id") ON DELETE SET NULL,
                    CONSTRAINT "FK_Subjects_Courses_CourseId" FOREIGN KEY ("CourseId") REFERENCES "Courses" ("Id") ON DELETE CASCADE
                );
                INSERT INTO "ef_temp_Subjects" ("Id", "Code", "MaxPoints", "CourseId", "ProfessorId")
                    SELECT "Id", "Code", "MaxPoints", "CourseId", "ProfessorId" FROM "Subjects";
                DROP TABLE "Subjects";
                ALTER TABLE "ef_temp_Subjects" RENAME TO "Subjects";
                CREATE INDEX "IX_Subjects_CourseId" ON "Subjects" ("CourseId");
                CREATE INDEX "IX_Subjects_ProfessorId" ON "Subjects" ("ProfessorId");

                COMMIT;
                PRAGMA foreign_keys = 1;
                """, suppressTransaction: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                -- Subjects without a professor cannot exist in the old shape. Delete them while foreign keys are still on,
                -- so their enrollments, attendance and excuses are deleted with them (no orphan rows).
                PRAGMA foreign_keys = 1;
                DELETE FROM "Subjects" WHERE "ProfessorId" IS NULL;
                PRAGMA foreign_keys = 0;
                BEGIN;

                -- Subjects: professor required again.
                CREATE TABLE "ef_temp_Subjects" (
                    "Id" INTEGER NOT NULL CONSTRAINT "PK_Subjects" PRIMARY KEY AUTOINCREMENT,
                    "Code" TEXT NOT NULL,
                    "MaxPoints" INTEGER NOT NULL,
                    "CourseId" INTEGER NOT NULL,
                    "ProfessorId" TEXT NOT NULL,
                    CONSTRAINT "FK_Subjects_AspNetUsers_ProfessorId" FOREIGN KEY ("ProfessorId") REFERENCES "AspNetUsers" ("Id") ON DELETE RESTRICT,
                    CONSTRAINT "FK_Subjects_Courses_CourseId" FOREIGN KEY ("CourseId") REFERENCES "Courses" ("Id") ON DELETE CASCADE
                );
                INSERT INTO "ef_temp_Subjects" SELECT "Id", "Code", "MaxPoints", "CourseId", "ProfessorId" FROM "Subjects";
                DROP TABLE "Subjects";
                ALTER TABLE "ef_temp_Subjects" RENAME TO "Subjects";
                CREATE INDEX "IX_Subjects_CourseId" ON "Subjects" ("CourseId");
                CREATE INDEX "IX_Subjects_ProfessorId" ON "Subjects" ("ProfessorId");

                -- AspNetUsers: CourseId column back, filled from StudentProfiles.
                CREATE TABLE "ef_temp_AspNetUsers" (
                    "Id" TEXT NOT NULL CONSTRAINT "PK_AspNetUsers" PRIMARY KEY,
                    "FullName" TEXT NOT NULL,
                    "CourseId" INTEGER NULL,
                    "UserName" TEXT NULL,
                    "NormalizedUserName" TEXT NULL,
                    "Email" TEXT NULL,
                    "NormalizedEmail" TEXT NULL,
                    "EmailConfirmed" INTEGER NOT NULL,
                    "PasswordHash" TEXT NULL,
                    "SecurityStamp" TEXT NULL,
                    "ConcurrencyStamp" TEXT NULL,
                    "PhoneNumber" TEXT NULL,
                    "PhoneNumberConfirmed" INTEGER NOT NULL,
                    "TwoFactorEnabled" INTEGER NOT NULL,
                    "LockoutEnd" TEXT NULL,
                    "LockoutEnabled" INTEGER NOT NULL,
                    "AccessFailedCount" INTEGER NOT NULL,
                    CONSTRAINT "FK_AspNetUsers_Courses_CourseId" FOREIGN KEY ("CourseId") REFERENCES "Courses" ("Id")
                );
                INSERT INTO "ef_temp_AspNetUsers"
                SELECT u."Id", u."FullName", p."CourseId", u."UserName", u."NormalizedUserName", u."Email", u."NormalizedEmail",
                    u."EmailConfirmed", u."PasswordHash", u."SecurityStamp", u."ConcurrencyStamp", u."PhoneNumber", u."PhoneNumberConfirmed",
                    u."TwoFactorEnabled", u."LockoutEnd", u."LockoutEnabled", u."AccessFailedCount"
                FROM "AspNetUsers" u LEFT JOIN "StudentProfiles" p ON p."UserId" = u."Id";
                DROP TABLE "AspNetUsers";
                ALTER TABLE "ef_temp_AspNetUsers" RENAME TO "AspNetUsers";
                CREATE INDEX "EmailIndex" ON "AspNetUsers" ("NormalizedEmail");
                CREATE INDEX "IX_AspNetUsers_CourseId" ON "AspNetUsers" ("CourseId");
                CREATE UNIQUE INDEX "UserNameIndex" ON "AspNetUsers" ("NormalizedUserName");
                DROP TABLE "StudentProfiles";

                COMMIT;
                PRAGMA foreign_keys = 1;
                """, suppressTransaction: true);
        }
    }
}
