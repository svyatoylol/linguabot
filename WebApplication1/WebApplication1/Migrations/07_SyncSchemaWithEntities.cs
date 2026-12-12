using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WebApplication1.Migrations
{
    /// <inheritdoc />
    public partial class SyncSchemaWithEntities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                -- 1. Users
                ALTER TABLE "Users" ADD COLUMN IF NOT EXISTS "Name" text NOT NULL DEFAULT 'Гость';
                ALTER TABLE "Users" ADD COLUMN IF NOT EXISTS "Email" text NULL;
                ALTER TABLE "Users" ADD COLUMN IF NOT EXISTS "PasswordHash" text NULL;
                ALTER TABLE "Users" ADD COLUMN IF NOT EXISTS "Phone" text NULL;
                ALTER TABLE "Users" ADD COLUMN IF NOT EXISTS "Role" text NOT NULL DEFAULT 'travel';
                ALTER TABLE "Users" ADD COLUMN IF NOT EXISTS "RemindersEnabled" boolean NOT NULL DEFAULT FALSE;
                ALTER TABLE "Users" ADD COLUMN IF NOT EXISTS "RemindersTime" text NOT NULL DEFAULT '19:00';
                ALTER TABLE "Users" ADD COLUMN IF NOT EXISTS "TimeZone" text NOT NULL DEFAULT 'UTC+3';
                ALTER TABLE "Users" ADD COLUMN IF NOT EXISTS "StreakDays" integer NOT NULL DEFAULT 1;
                ALTER TABLE "Users" ADD COLUMN IF NOT EXISTS "DaysLearning" integer NOT NULL DEFAULT 1;
                ALTER TABLE "Users" ADD COLUMN IF NOT EXISTS "LastActiveDate" timestamp with time zone NULL;
                CREATE INDEX IF NOT EXISTS "IX_Users_Email" ON "Users" ("Email");

                -- 2. UserSettings
                ALTER TABLE "UserSettings" ADD COLUMN IF NOT EXISTS "GeminiApiKey" text NULL;

                -- 3. UserLanguageProfiles
                ALTER TABLE "UserLanguageProfiles" ADD COLUMN IF NOT EXISTS "GrammarScore" integer NOT NULL DEFAULT 65;
                ALTER TABLE "UserLanguageProfiles" ADD COLUMN IF NOT EXISTS "SpeakingScore" integer NOT NULL DEFAULT 60;
                ALTER TABLE "UserLanguageProfiles" ADD COLUMN IF NOT EXISTS "PhoneticsScore" integer NOT NULL DEFAULT 55;
                ALTER TABLE "UserLanguageProfiles" ADD COLUMN IF NOT EXISTS "VocabScore" integer NOT NULL DEFAULT 70;
                ALTER TABLE "UserLanguageProfiles" ADD COLUMN IF NOT EXISTS "WritingScore" integer NOT NULL DEFAULT 65;

                -- 4. DialogueSessions (idempotent with legacy Program.cs startup DDL)
                ALTER TABLE "DialogueSessions" ADD COLUMN IF NOT EXISTS "UsedHintsCount" integer NOT NULL DEFAULT 0;
                ALTER TABLE "DialogueSessions" ADD COLUMN IF NOT EXISTS "IndependentTurnsCount" integer NOT NULL DEFAULT 0;
                ALTER TABLE "DialogueSessions" ADD COLUMN IF NOT EXISTS "Mode" text NOT NULL DEFAULT 'Standard';
                ALTER TABLE "DialogueSessions" ADD COLUMN IF NOT EXISTS "ScenarioTitle" text NOT NULL DEFAULT 'Знакомство';
                ALTER TABLE "DialogueSessions" ADD COLUMN IF NOT EXISTS "LanguageCode" text NOT NULL DEFAULT 'en';
                ALTER TABLE "DialogueSessions" ADD COLUMN IF NOT EXISTS "Level" text NOT NULL DEFAULT 'A1-A2';
                CREATE INDEX IF NOT EXISTS "IX_DialogueSessions_StartedAt" ON "DialogueSessions" ("StartedAt");

                -- 5. DialogueMessages
                ALTER TABLE "DialogueMessages" ADD COLUMN IF NOT EXISTS "UsedHint" boolean NOT NULL DEFAULT FALSE;
                ALTER TABLE "DialogueMessages" ADD COLUMN IF NOT EXISTS "IsVoice" boolean NOT NULL DEFAULT FALSE;
                ALTER TABLE "DialogueMessages" ADD COLUMN IF NOT EXISTS "AudioUrl" text NULL;
                DROP INDEX IF EXISTS "IX_DialogueMessages_SessionId_CreatedAt";
                CREATE INDEX IF NOT EXISTS "IX_DialogueMessages_SessionId" ON "DialogueMessages" ("SessionId");
                CREATE INDEX IF NOT EXISTS "IX_DialogueMessages_CreatedAt" ON "DialogueMessages" ("CreatedAt");
                ALTER TABLE "DialogueMessages" DROP CONSTRAINT IF EXISTS "FK_DialogueMessages_DialogueMessages_ReplyToMessageId";
                ALTER TABLE "DialogueMessages" ADD CONSTRAINT "FK_DialogueMessages_DialogueMessages_ReplyToMessageId"
                    FOREIGN KEY ("ReplyToMessageId") REFERENCES "DialogueMessages" ("Id") ON DELETE SET NULL;

                -- 6. DialogueAnalyses
                ALTER TABLE "DialogueAnalyses" ADD COLUMN IF NOT EXISTS "ErrorCount" integer NOT NULL DEFAULT 0;

                -- 7. DetectedErrors
                DROP INDEX IF EXISTS "IX_DetectedErrors_SessionId_Category";
                CREATE INDEX IF NOT EXISTS "IX_DetectedErrors_SessionId" ON "DetectedErrors" ("SessionId");

                -- 8. Exercises
                ALTER TABLE "Exercises" ADD COLUMN IF NOT EXISTS "Category" text NOT NULL DEFAULT 'Grammar';
                ALTER TABLE "Exercises" ADD COLUMN IF NOT EXISTS "Level" text NOT NULL DEFAULT 'A1-A2';
                ALTER TABLE "Exercises" ADD COLUMN IF NOT EXISTS "LanguageCode" text NOT NULL DEFAULT 'en';
                ALTER TABLE "Exercises" ADD COLUMN IF NOT EXISTS "AudioText" text NULL;
                ALTER TABLE "Exercises" ALTER COLUMN "SessionId" DROP NOT NULL;
                DROP INDEX IF EXISTS "IX_Exercises_SessionId_Order";
                CREATE INDEX IF NOT EXISTS "IX_Exercises_SessionId" ON "Exercises" ("SessionId");

                -- 9. ExerciseAttempts
                ALTER TABLE "ExerciseAttempts" ADD COLUMN IF NOT EXISTS "UserId" uuid NULL;
                ALTER TABLE "ExerciseAttempts" ADD COLUMN IF NOT EXISTS "UsedHint" boolean NOT NULL DEFAULT FALSE;
                DROP INDEX IF EXISTS "IX_ExerciseAttempts_ExerciseId_AttemptedAt";
                CREATE INDEX IF NOT EXISTS "IX_ExerciseAttempts_ExerciseId" ON "ExerciseAttempts" ("ExerciseId");

                -- 10. PlacementTestAnswers
                DROP INDEX IF EXISTS "IX_PlacementTestAnswers_PlacementTestSessionId_AnsweredAt";
                CREATE UNIQUE INDEX IF NOT EXISTS "IX_PlacementTestAnswers_PlacementTestSessionId_PlacementTestQuestionId"
                    ON "PlacementTestAnswers" ("PlacementTestSessionId", "PlacementTestQuestionId");

                -- 11. DictionaryWords
                CREATE TABLE IF NOT EXISTS "DictionaryWords" (
                    "Id" uuid NOT NULL,
                    "UserId" uuid NOT NULL,
                    "Word" text NOT NULL,
                    "Translation" text NOT NULL,
                    "Transcription" text NOT NULL,
                    "ContextPhrase" text NOT NULL,
                    "LanguageCode" text NOT NULL,
                    "RepetitionIntervalDays" integer NOT NULL,
                    "ConsecutiveCorrectAnswers" integer NOT NULL,
                    "IsMastered" boolean NOT NULL,
                    "AddedAt" timestamp with time zone NOT NULL,
                    "NextReviewAt" timestamp with time zone NOT NULL,
                    CONSTRAINT "PK_DictionaryWords" PRIMARY KEY ("Id"),
                    CONSTRAINT "FK_DictionaryWords_Users_UserId" FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE CASCADE
                );
                CREATE INDEX IF NOT EXISTS "IX_DictionaryWords_UserId_Word_LanguageCode"
                    ON "DictionaryWords" ("UserId", "Word", "LanguageCode");

                -- 12. DailyPlanItems
                CREATE TABLE IF NOT EXISTS "DailyPlanItems" (
                    "Id" uuid NOT NULL,
                    "UserId" uuid NOT NULL,
                    "LanguageCode" text NOT NULL,
                    "StepIndex" integer NOT NULL,
                    "Title" text NOT NULL,
                    "Subtitle" text NOT NULL,
                    "Type" text NOT NULL,
                    "ActionTarget" text NOT NULL,
                    "IsCompleted" boolean NOT NULL,
                    "CompletedAt" timestamp with time zone NULL,
                    "DayDate" text NOT NULL,
                    "Source" text NOT NULL,
                    CONSTRAINT "PK_DailyPlanItems" PRIMARY KEY ("Id"),
                    CONSTRAINT "FK_DailyPlanItems_Users_UserId" FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE CASCADE
                );
                CREATE INDEX IF NOT EXISTS "IX_DailyPlanItems_UserId" ON "DailyPlanItems" ("UserId");

                -- 13. Achievements
                CREATE TABLE IF NOT EXISTS "Achievements" (
                    "Id" uuid NOT NULL,
                    "UserId" uuid NOT NULL,
                    "Code" text NOT NULL,
                    "Title" text NOT NULL,
                    "Description" text NOT NULL,
                    "Icon" text NOT NULL,
                    "UnlockedAt" timestamp with time zone NOT NULL,
                    CONSTRAINT "PK_Achievements" PRIMARY KEY ("Id"),
                    CONSTRAINT "FK_Achievements_Users_UserId" FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE CASCADE
                );
                CREATE INDEX IF NOT EXISTS "IX_Achievements_UserId" ON "Achievements" ("UserId");

                -- 14. Recommendations
                CREATE TABLE IF NOT EXISTS "Recommendations" (
                    "Id" uuid NOT NULL,
                    "UserId" uuid NOT NULL,
                    "LanguageCode" text NOT NULL DEFAULT 'en',
                    "Topic" text NOT NULL,
                    "Description" text NOT NULL,
                    "RecommendedAction" text NOT NULL,
                    "TargetId" text NOT NULL,
                    "IsActive" boolean NOT NULL,
                    "CreatedAt" timestamp with time zone NOT NULL,
                    CONSTRAINT "PK_Recommendations" PRIMARY KEY ("Id"),
                    CONSTRAINT "FK_Recommendations_Users_UserId" FOREIGN KEY ("UserId") REFERENCES "Users" ("Id") ON DELETE CASCADE
                );
                ALTER TABLE "Recommendations" ADD COLUMN IF NOT EXISTS "LanguageCode" text NOT NULL DEFAULT 'en';
                CREATE INDEX IF NOT EXISTS "IX_Recommendations_UserId" ON "Recommendations" ("UserId");
                CREATE INDEX IF NOT EXISTS "IX_Recommendations_UserId_LanguageCode" ON "Recommendations" ("UserId", "LanguageCode");
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "Achievements");
            migrationBuilder.DropTable(name: "DailyPlanItems");
            migrationBuilder.DropTable(name: "DictionaryWords");
            migrationBuilder.DropTable(name: "Recommendations");

            migrationBuilder.DropIndex(
                name: "IX_PlacementTestAnswers_PlacementTestSessionId_PlacementTestQuestionId",
                table: "PlacementTestAnswers");

            migrationBuilder.CreateIndex(
                name: "IX_PlacementTestAnswers_PlacementTestSessionId_AnsweredAt",
                table: "PlacementTestAnswers",
                columns: new[] { "PlacementTestSessionId", "AnsweredAt" });

            migrationBuilder.DropIndex(name: "IX_ExerciseAttempts_ExerciseId", table: "ExerciseAttempts");
            migrationBuilder.DropColumn(name: "UserId", table: "ExerciseAttempts");
            migrationBuilder.DropColumn(name: "UsedHint", table: "ExerciseAttempts");
            migrationBuilder.CreateIndex(
                name: "IX_ExerciseAttempts_ExerciseId_AttemptedAt",
                table: "ExerciseAttempts",
                columns: new[] { "ExerciseId", "AttemptedAt" });

            migrationBuilder.DropIndex(name: "IX_Exercises_SessionId", table: "Exercises");
            migrationBuilder.DropColumn(name: "Category", table: "Exercises");
            migrationBuilder.DropColumn(name: "Level", table: "Exercises");
            migrationBuilder.DropColumn(name: "LanguageCode", table: "Exercises");
            migrationBuilder.DropColumn(name: "AudioText", table: "Exercises");
            migrationBuilder.AlterColumn<Guid>(
                name: "SessionId",
                table: "Exercises",
                type: "uuid",
                nullable: false,
                defaultValue: Guid.Empty,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
            migrationBuilder.CreateIndex(
                name: "IX_Exercises_SessionId_Order",
                table: "Exercises",
                columns: new[] { "SessionId", "Order" });

            migrationBuilder.DropIndex(name: "IX_DetectedErrors_SessionId", table: "DetectedErrors");
            migrationBuilder.CreateIndex(
                name: "IX_DetectedErrors_SessionId_Category",
                table: "DetectedErrors",
                columns: new[] { "SessionId", "Category" });

            migrationBuilder.DropColumn(name: "ErrorCount", table: "DialogueAnalyses");

            migrationBuilder.DropForeignKey(
                name: "FK_DialogueMessages_DialogueMessages_ReplyToMessageId",
                table: "DialogueMessages");
            migrationBuilder.AddForeignKey(
                name: "FK_DialogueMessages_DialogueMessages_ReplyToMessageId",
                table: "DialogueMessages",
                column: "ReplyToMessageId",
                principalTable: "DialogueMessages",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.DropIndex(name: "IX_DialogueMessages_SessionId", table: "DialogueMessages");
            migrationBuilder.DropIndex(name: "IX_DialogueMessages_CreatedAt", table: "DialogueMessages");
            migrationBuilder.DropColumn(name: "UsedHint", table: "DialogueMessages");
            migrationBuilder.DropColumn(name: "IsVoice", table: "DialogueMessages");
            migrationBuilder.DropColumn(name: "AudioUrl", table: "DialogueMessages");
            migrationBuilder.CreateIndex(
                name: "IX_DialogueMessages_SessionId_CreatedAt",
                table: "DialogueMessages",
                columns: new[] { "SessionId", "CreatedAt" });

            migrationBuilder.DropIndex(name: "IX_DialogueSessions_StartedAt", table: "DialogueSessions");
            migrationBuilder.DropColumn(name: "UsedHintsCount", table: "DialogueSessions");
            migrationBuilder.DropColumn(name: "IndependentTurnsCount", table: "DialogueSessions");
            migrationBuilder.DropColumn(name: "Mode", table: "DialogueSessions");
            migrationBuilder.DropColumn(name: "ScenarioTitle", table: "DialogueSessions");

            migrationBuilder.DropColumn(name: "GrammarScore", table: "UserLanguageProfiles");
            migrationBuilder.DropColumn(name: "SpeakingScore", table: "UserLanguageProfiles");
            migrationBuilder.DropColumn(name: "PhoneticsScore", table: "UserLanguageProfiles");
            migrationBuilder.DropColumn(name: "VocabScore", table: "UserLanguageProfiles");
            migrationBuilder.DropColumn(name: "WritingScore", table: "UserLanguageProfiles");

            migrationBuilder.DropColumn(name: "GeminiApiKey", table: "UserSettings");

            migrationBuilder.DropIndex(name: "IX_Users_Email", table: "Users");
            migrationBuilder.DropColumn(name: "Name", table: "Users");
            migrationBuilder.DropColumn(name: "Email", table: "Users");
            migrationBuilder.DropColumn(name: "PasswordHash", table: "Users");
            migrationBuilder.DropColumn(name: "Phone", table: "Users");
            migrationBuilder.DropColumn(name: "Role", table: "Users");
            migrationBuilder.DropColumn(name: "RemindersEnabled", table: "Users");
            migrationBuilder.DropColumn(name: "RemindersTime", table: "Users");
            migrationBuilder.DropColumn(name: "TimeZone", table: "Users");
            migrationBuilder.DropColumn(name: "StreakDays", table: "Users");
            migrationBuilder.DropColumn(name: "DaysLearning", table: "Users");
            migrationBuilder.DropColumn(name: "LastActiveDate", table: "Users");
        }
    }
}
