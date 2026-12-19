BEGIN;
CREATE SCHEMA IF NOT EXISTS recommendations;
CREATE TABLE IF NOT EXISTS recommendations."DailyRecommendations" (
    "Id" uuid PRIMARY KEY,
    "UserId" uuid NOT NULL,
    "TargetUserId" uuid NOT NULL,
    "PeerName" text NOT NULL DEFAULT '',
    "PeerSign" varchar(16) NOT NULL DEFAULT '',
    "Date" date NOT NULL,
    "Score" integer NOT NULL,
    "Reason" text NOT NULL,
    "CreatedAt" timestamptz NOT NULL DEFAULT now(),
    UNIQUE ("UserId", "TargetUserId", "Date")
);
CREATE INDEX IF NOT EXISTS "IX_DailyRecommendations_User_Date"
    ON recommendations."DailyRecommendations" ("UserId", "Date");
COMMIT;
