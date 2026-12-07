namespace FieldEvents.Api.Endpoints;

/// <summary>
/// The planned API beyond the end-to-end flow. Each endpoint is protected by the right role and
/// answers 501 Not Implemented; the domain behind most of them (the state machine) is implemented
/// and tested. See docs/architecture.md, section 1.
/// </summary>
public static class SkeletonEndpoints
{
    public static void MapSkeletonEndpoints(this IEndpointRouteBuilder app)
    {
        var dispatcher = app.MapGroup("/api").RequireAuthorization(Policies.Dispatcher);
        dispatcher.MapPost("/events/{id:guid}/assign", NotImplemented);     // assign or transfer to a technician
        dispatcher.MapPost("/events/{id:guid}/priority", NotImplemented);   // change priority
        dispatcher.MapPost("/claims/{id:guid}/decision", NotImplemented);   // approve or reject a claim
        dispatcher.MapGet("/technicians", NotImplemented);                  // technicians with connection status
        dispatcher.MapPut("/settings/claim-mode", NotImplemented);          // RequiresApproval or FirstComeFirstServed

        var technician = app.MapGroup("/api").RequireAuthorization(Policies.Technician);
        technician.MapGet("/my/events", NotImplemented);                    // events assigned to me
        technician.MapPost("/events/{id:guid}/status", NotImplemented);     // change status through the state machine
        technician.MapPost("/events/{id:guid}/comments", NotImplemented);   // send a note to the dispatcher
        technician.MapPost("/events/{id:guid}/claims", NotImplemented);     // ask to take an unassigned event
    }

    private static IResult NotImplemented() => Results.StatusCode(StatusCodes.Status501NotImplemented);
}
