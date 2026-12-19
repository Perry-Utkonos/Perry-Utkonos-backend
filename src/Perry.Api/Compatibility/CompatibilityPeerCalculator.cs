using System.Globalization;
using Compatibility.Contracts;
using MediatR;
using Profiles.Contracts;

namespace Perry.Api.Compatibility;

// Resolves both people from their private profile birth dates, so the browser
// never receives or sends another user's birth date just to draw the report.
public sealed class CompatibilityPeerCalculator(ISender sender)
{
    public async Task<CompatibilityReportDto> Calculate(Guid actor, Guid peerId, CancellationToken ct)
    {
        if (peerId == Guid.Empty || actor == peerId)
            throw new CompatibilityException(400, "Выберите другого участника.");
        ProfileCompatibilityData me;
        ProfileCompatibilityData peer;
        try
        {
            me = await sender.Send(new GetProfileBirthData(actor, actor), ct);
            peer = await sender.Send(new GetProfileBirthData(actor, peerId), ct);
        }
        catch (ProfileException ex)
        {
            throw new CompatibilityException(ex.Status, ex.Status == 404 ? "Анкета не найдена." : ex.Message);
        }
        if (me.BirthDate is null || peer.BirthDate is null)
            throw new CompatibilityException(400, "Чтобы рассчитать совместимость, укажите дату рождения в обеих анкетах.");

        static CompatibilityPersonInput Person(ProfileCompatibilityData p) => new(
            p.BirthDate!.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Name: p.DisplayName);
        return await sender.Send(new CalculateCompatibility(Person(me), Person(peer)), ct);
    }
}
