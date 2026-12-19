using System.Globalization;
using Compatibility.Contracts;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Profiles.Contracts;
using Profiles.Infrastructure;

namespace Perry.Api.Compatibility;

// Resolves both people from their private profile birth dates, so the browser
// never receives or sends another user's birth date just to draw the report.
public sealed class CompatibilityPeerCalculator(ISender sender, IServiceProvider services)
{
    private sealed record ProfileBirth(Guid UserId, string DisplayName, DateOnly? BirthDate, bool Visible);

    public async Task<CompatibilityReportDto> Calculate(Guid actor, Guid peerId, CancellationToken ct)
    {
        if (peerId == Guid.Empty || actor == peerId)
            throw new CompatibilityException(400, "Выберите другого участника.");
        var profiles = services.GetService<ProfileDb>()
            ?? throw new CompatibilityException(503, "Модуль анкет выключен.");
        var access = services.GetService<IProfileAccess>();
        if (access is not null && await access.IsBlocked(actor, peerId, ct))
            throw new CompatibilityException(404, "Анкета не найдена.");

        var rows = await profiles.Database.SqlQuery<ProfileBirth>($"""
            SELECT "UserId", "DisplayName", "BirthDate", "Visible"
            FROM profiles."Profiles"
            WHERE "UserId" IN ({actor}, {peerId})
            """).ToListAsync(ct);
        var me = rows.SingleOrDefault(x => x.UserId == actor)
            ?? throw new CompatibilityException(404, "Анкета не найдена.");
        var peer = rows.SingleOrDefault(x => x.UserId == peerId);
        if (peer is null || !peer.Visible)
            throw new CompatibilityException(404, "Анкета не найдена.");
        if (me.BirthDate is null || peer.BirthDate is null)
            throw new CompatibilityException(400, "Чтобы рассчитать совместимость, укажите дату рождения в обеих анкетах.");

        static CompatibilityPersonInput Person(ProfileBirth p) => new(
            p.BirthDate!.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Name: p.DisplayName);
        return await sender.Send(new CalculateCompatibility(Person(me), Person(peer)), ct);
    }
}
