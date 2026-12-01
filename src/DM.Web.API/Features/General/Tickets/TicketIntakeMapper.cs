using DM.Domain.Moderation.Features.Tickets;
using Riok.Mapperly.Abstractions;

namespace DM.Web.API.Features.General.Tickets;

/// <summary>
/// Compile-time mapper for the public ticket intake
/// </summary>
[Mapper]
public partial class TicketIntakeMapper
{
    /// <summary>
    /// Intake request to the domain create command. The honeypot field stays
    /// behind on purpose: the refusal check reads it from the request, and the
    /// domain command has no business carrying bot bait, nor the fill time read
    /// by the same kind of check.
    /// </summary>
    [MapperIgnoreSource(nameof(CreateTicketIntakeRequest.Website))]
    [MapperIgnoreSource(nameof(CreateTicketIntakeRequest.FillTimeMs))]
    public partial CreateTicketIntake ToCreateTicketIntake(CreateTicketIntakeRequest request);
}
