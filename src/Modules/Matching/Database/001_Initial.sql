BEGIN;
CREATE SCHEMA IF NOT EXISTS matching;
CREATE TABLE IF NOT EXISTS matching."Pairs" (
    "A" uuid NOT NULL REFERENCES profiles."Profiles" ("UserId") ON DELETE CASCADE,
    "B" uuid NOT NULL REFERENCES profiles."Profiles" ("UserId") ON DELETE CASCADE,
    "VoteA" smallint NOT NULL DEFAULT 0 CHECK ("VoteA" BETWEEN -1 AND 1),
    "VoteB" smallint NOT NULL DEFAULT 0 CHECK ("VoteB" BETWEEN -1 AND 1),
    "BlockA" boolean NOT NULL DEFAULT false,
    "BlockB" boolean NOT NULL DEFAULT false,
    "MatchId" uuid UNIQUE,
    "MatchedAt" timestamptz,
    "Pending" boolean NOT NULL DEFAULT false,
    PRIMARY KEY ("A","B"),
    CHECK ("A" < "B"),
    CHECK (("MatchId" IS NOT NULL) = ("MatchedAt" IS NOT NULL)),
    CHECK (("MatchId" IS NOT NULL) = ("VoteA" = 1 AND "VoteB" = 1 AND NOT "BlockA" AND NOT "BlockB"))
);
ALTER TABLE matching."Pairs" ADD COLUMN IF NOT EXISTS "SavedNameA" varchar(80);
ALTER TABLE matching."Pairs" ADD COLUMN IF NOT EXISTS "SavedNameB" varchar(80);
CREATE INDEX IF NOT EXISTS "IX_Pairs_B" ON matching."Pairs" ("B");
CREATE INDEX IF NOT EXISTS "IX_Pairs_Pending" ON matching."Pairs" ("MatchedAt") WHERE "Pending";
COMMIT;
