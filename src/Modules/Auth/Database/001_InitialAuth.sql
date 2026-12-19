BEGIN;
CREATE SCHEMA IF NOT EXISTS identity;
-- Upgrade only the old Users table. Leave unrelated objects in auth alone.
DO $$
BEGIN
    IF to_regclass('auth."Users"') IS NOT NULL THEN
        IF to_regclass('identity."Users"') IS NOT NULL THEN
            RAISE EXCEPTION 'Both auth.Users and identity.Users exist, manual reconciliation needed';
        END IF;
        ALTER TABLE auth."Users" SET SCHEMA identity;
    END IF;
END $$;
CREATE TABLE IF NOT EXISTS identity."Users" (
    "Id" uuid PRIMARY KEY,
    "Username" varchar(32) NOT NULL,
    "NormalizedUsername" varchar(32) NOT NULL,
    "PasswordHash" varchar(512) NOT NULL,
    "ZodiacSign" varchar(16) NOT NULL DEFAULT '',
    "CreatedAt" timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);
ALTER TABLE identity."Users" ADD COLUMN IF NOT EXISTS "NormalizedUsername" varchar(32);
UPDATE identity."Users" SET "NormalizedUsername" = upper("Username") WHERE "NormalizedUsername" IS NULL;
ALTER TABLE identity."Users" ALTER COLUMN "NormalizedUsername" SET NOT NULL;
CREATE UNIQUE INDEX IF NOT EXISTS "IX_Users_NormalizedUsername" ON identity."Users" ("NormalizedUsername");
ALTER TABLE identity."Users" ADD COLUMN IF NOT EXISTS "Email" varchar(254);
CREATE UNIQUE INDEX IF NOT EXISTS "IX_Users_Email" ON identity."Users" ("Email");
ALTER TABLE identity."Users" ADD COLUMN IF NOT EXISTS "BirthDate" date;
ALTER TABLE identity."Users" ADD COLUMN IF NOT EXISTS "BirthTime" time;
ALTER TABLE identity."Users" ADD COLUMN IF NOT EXISTS "BirthCity" varchar(120);
ALTER TABLE identity."Users" ADD COLUMN IF NOT EXISTS "BirthLatitude" double precision;
ALTER TABLE identity."Users" ADD COLUMN IF NOT EXISTS "BirthLongitude" double precision;
ALTER TABLE identity."Users" ADD COLUMN IF NOT EXISTS "BirthUtcOffsetMinutes" integer;
ALTER TABLE identity."Users" ADD COLUMN IF NOT EXISTS "NatalChart" text;

CREATE TABLE IF NOT EXISTS identity."Sessions" (
    "Id" uuid PRIMARY KEY,
    "UserId" uuid NOT NULL REFERENCES identity."Users" ("Id") ON DELETE CASCADE,
    "ExpiresAt" timestamptz NOT NULL,
    "Revoked" boolean NOT NULL DEFAULT false
);
CREATE TABLE IF NOT EXISTS identity."RefreshTokens" (
    "Hash" text PRIMARY KEY,
    "SessionId" uuid NOT NULL REFERENCES identity."Sessions" ("Id") ON DELETE CASCADE,
    "Used" boolean NOT NULL DEFAULT false
);
CREATE INDEX IF NOT EXISTS "IX_Refresh_Session" ON identity."RefreshTokens" ("SessionId");
CREATE TABLE IF NOT EXISTS identity."RegistrationOutbox" (
    "UserId" uuid PRIMARY KEY REFERENCES identity."Users" ("Id") ON DELETE CASCADE,
    "CreatedAt" timestamptz NOT NULL DEFAULT now()
);
COMMIT;
