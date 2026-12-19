BEGIN;
CREATE SCHEMA IF NOT EXISTS horoscope;
CREATE TABLE IF NOT EXISTS horoscope."DailyHoroscopes" (
    "ZodiacSign" varchar(16) NOT NULL,
    "Date" date NOT NULL,
    "Text" text NOT NULL,
    "UpdatedAt" timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY ("ZodiacSign", "Date")
);
CREATE TABLE IF NOT EXISTS horoscope."DailyRuns" (
    "Date" date PRIMARY KEY,
    "CompletedAt" timestamptz NOT NULL DEFAULT now()
);
COMMIT;
