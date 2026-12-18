using System.Text.Json.Serialization;
using MediatR;

namespace Compatibility.Contracts;

public sealed record CompatibilityPersonInput(
    [property: JsonPropertyName("birth_date")] string? BirthDate,
    [property: JsonPropertyName("birth_time")] string? BirthTime = null,
    [property: JsonPropertyName("time_accuracy")] string? TimeAccuracy = null,
    [property: JsonPropertyName("tz")] string? Tz = null,
    [property: JsonPropertyName("place")] CompatibilityPlaceInput? Place = null,
    [property: JsonPropertyName("name")] string? Name = null);

public sealed record CompatibilityPlaceInput(
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("lat")] double? Lat,
    [property: JsonPropertyName("lon")] double? Lon);

public sealed record CompatibilityRequest(
    [property: JsonPropertyName("a")] CompatibilityPersonInput? A,
    [property: JsonPropertyName("b")] CompatibilityPersonInput? B);

public sealed record CalculateCompatibility(CompatibilityPersonInput? A, CompatibilityPersonInput? B)
    : IRequest<CompatibilityReportDto>;

public sealed record CompatibilityReportDto(
    [property: JsonPropertyName("version")] string Version,
    [property: JsonPropertyName("input_summary")] CompatibilityInputSummaryDto InputSummary,
    [property: JsonPropertyName("result")] CompatibilityResultDto Result);

public sealed record CompatibilityInputSummaryDto(
    [property: JsonPropertyName("a")] CompatibilityPersonSummaryDto A,
    [property: JsonPropertyName("b")] CompatibilityPersonSummaryDto B,
    [property: JsonPropertyName("completeness")] string Completeness);

public sealed record CompatibilityPersonSummaryDto(
    [property: JsonPropertyName("birth_date")] string BirthDate,
    [property: JsonPropertyName("birth_time")] string? BirthTime,
    [property: JsonPropertyName("place")] CompatibilityPlaceInput? Place,
    [property: JsonPropertyName("name")] string? Name);

public sealed record CompatibilityResultDto(
    [property: JsonPropertyName("overall")] int Overall,
    [property: JsonPropertyName("band")] string Band,
    [property: JsonPropertyName("confidence_astro")] double ConfidenceAstro,
    [property: JsonPropertyName("spheres")] CompatibilitySpheresDto Spheres,
    [property: JsonPropertyName("modules")] CompatibilityModuleDto[] Modules,
    [property: JsonPropertyName("flags")] CompatibilityFlagDto[] Flags,
    [property: JsonPropertyName("highlights")] CompatibilityHighlightDto[] Highlights,
    [property: JsonPropertyName("asymmetry")] CompatibilityAsymmetryDto Asymmetry,
    [property: JsonPropertyName("disclaimer")] string Disclaimer);

public sealed record CompatibilitySpheresDto(
    [property: JsonPropertyName("attraction")] int Attraction,
    [property: JsonPropertyName("emotions")] int Emotions,
    [property: JsonPropertyName("household")] int Household,
    [property: JsonPropertyName("growth")] int Growth);

public sealed record CompatibilityModuleDto(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("score")] double Score,
    [property: JsonPropertyName("weight_base")] double WeightBase,
    [property: JsonPropertyName("weight_active")] double WeightActive,
    [property: JsonPropertyName("confidence")] double Confidence,
    [property: JsonPropertyName("summary")] string Summary,
    [property: JsonPropertyName("details")] Dictionary<string, object?> Details,
    [property: JsonPropertyName("flags")] CompatibilityFlagDto[] Flags,
    [property: JsonPropertyName("asymmetry")] CompatibilityAsymmetryDto? Asymmetry);

public sealed record CompatibilityFlagDto(
    [property: JsonPropertyName("severity")] string Severity,
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("module")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Module = null);

public sealed record CompatibilityHighlightDto(
    [property: JsonPropertyName("module")] string Module,
    [property: JsonPropertyName("text")] string Text);

public sealed record CompatibilityAsymmetryDto(
    [property: JsonPropertyName("A_to_B")] CompatibilityDirectedDto AtoB,
    [property: JsonPropertyName("B_to_A")] CompatibilityDirectedDto BtoA);

public sealed record CompatibilityDirectedDto(
    [property: JsonPropertyName("score")] double? Score,
    [property: JsonPropertyName("notes")] string[] Notes);

public sealed class CompatibilityException(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}
