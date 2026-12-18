BEGIN;
CREATE SCHEMA IF NOT EXISTS profiles;
CREATE TABLE IF NOT EXISTS profiles."Profiles" (
    "UserId" uuid PRIMARY KEY REFERENCES identity."Users" ("Id") ON DELETE CASCADE,
    "Username" varchar(32) NOT NULL,
    "AvatarUrl" text,
    "Interests" text[] NOT NULL DEFAULT ARRAY[]::text[],
    "Goals" text[] NOT NULL DEFAULT ARRAY[]::text[],
    "Sign" varchar(40),
    "Gender" varchar(40),
    "DisplayName" varchar(80) NOT NULL,
    "Bio" varchar(500) NOT NULL DEFAULT '',
    "City" varchar(120) NOT NULL DEFAULT '',
    "Photos" text[] NOT NULL DEFAULT ARRAY[]::text[],
    "Visible" boolean NOT NULL DEFAULT true,
    "BirthDate" date,
    "BirthTime" time,
    "BirthCity" varchar(120),
    "UpdatedAt" timestamptz NOT NULL DEFAULT now()
);

-- Existing accounts and local fixtures predate the registration event.
INSERT INTO profiles."Profiles" ("UserId","Username","DisplayName","Sign","BirthDate","BirthTime","BirthCity")
SELECT "Id","Username","Username",NULLIF("ZodiacSign",''),"BirthDate","BirthTime","BirthCity" FROM identity."Users"
ON CONFLICT ("UserId") DO NOTHING;
COMMIT;
