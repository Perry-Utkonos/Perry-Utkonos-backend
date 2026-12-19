using Npgsql;

internal static class SharedDatabase
{
    internal static async Task ConfigureAsync(ConfigurationManager config, IHostEnvironment environment)
    {
        if (!environment.IsDevelopment() || new[] { "Chat", "Auth", "Scrapper", "Recommendations" }
                .Any(m => config.GetValue<bool>($"{m}:Local:Enabled")))
            throw new InvalidOperationException("Shared требует Development без локальной инициализации схем.");

        var password = config["Shared:Password"];
        if (string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("Задайте Shared:Password в User Secrets или Shared__Password в окружении.");

        var connection = new NpgsqlConnectionStringBuilder
        {
            Host = "100.64.0.11", Port = 5432, Database = "postgres", Username = config["Shared:Username"] ?? "postgres",
            Password = password, SslMode = SslMode.Disable, Timeout = 6, ApplicationName = "Perry.Api.Shared"
        }.ConnectionString;

        // Validate the shared schema without running local migrations or inserting demo users.
        await using var db = new NpgsqlConnection(connection);
        try
        {
            await db.OpenAsync();
            await using var check = new NpgsqlCommand("""
                SELECT "Users"."Email", "Users"."BirthLatitude", "Users"."BirthLongitude",
                    "Users"."BirthUtcOffsetMinutes", "Users"."NatalChart", "Profiles"."OnboardingCompleted"
                FROM identity."Users", identity."Sessions", identity."RefreshTokens",
                    identity."RegistrationOutbox", profiles."Profiles", matching."Pairs",
                    chat."Conversations", chat."Messages", chat."Reads", chat."Outbox",
                    horoscope."DailyHoroscopes", horoscope."DailyRuns", recommendations."DailyRecommendations" LIMIT 0
                """, db);
            await check.ExecuteNonQueryAsync();
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UndefinedColumn)
        {
            throw new InvalidOperationException("Обновите схемы Auth и Profiles по инструкциям в Modules/Profiles/README.md.", ex);
        }
        catch (NpgsqlException ex)
        {
            throw new InvalidOperationException("Общая база недоступна. Проверьте Tailscale, пароль и схемы PostgreSQL.", ex);
        }

        config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Auth"] = connection,
            ["ConnectionStrings:Chat"] = connection,
            ["ConnectionStrings:Scrapper"] = connection,
            ["ConnectionStrings:Recommendations"] = connection,
            ["Scrapper:Enabled"] = "true",
            ["Recommendations:Enabled"] = "true",
            ["Auth:Enabled"] = "true",
            ["Chat:Enabled"] = "true",
            ["Social:Enabled"] = "true",
            ["Logging:LogLevel:Microsoft.EntityFrameworkCore.Database.Command"] = "Warning"
        });
    }
}
