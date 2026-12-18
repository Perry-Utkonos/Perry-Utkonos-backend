using Compatibility.Contracts;
using MediatR;

namespace Compatibility.Application;

public sealed class CompatibilityHandlers : IRequestHandler<CalculateCompatibility, CompatibilityReportDto>
{
    public Task<CompatibilityReportDto> Handle(CalculateCompatibility request, CancellationToken cancellationToken) =>
        Task.FromResult(CompatibilityEngine.Calculate(request.A, request.B));
}
