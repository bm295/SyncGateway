using SyncGateway.Api.Contracts;
using SyncGateway.Application.Sync;
using SyncGateway.Domain.Sync;

namespace SyncGateway.Api.Validation;

public sealed class SyncRequestValidator
{
    public IReadOnlyList<string> Validate(SyncRequest request, string tenantId, string clientId)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(request.EntityType))
        {
            errors.Add("EntityType is required.");
        }

        if (string.IsNullOrWhiteSpace(request.CorrelationId))
        {
            errors.Add("CorrelationId is required.");
        }

        if (!SyncCursorToken.TryRead(request.Cursor, tenantId, clientId, request.EntityType, out _))
        {
            errors.Add("Cursor is invalid or does not match this tenant, client, and entity type.");
        }

        if (request.Changes is null)
        {
            errors.Add("Changes is required.");
            return errors;
        }

        foreach (var change in request.Changes)
        {
            ValidateChange(change, errors);
            if (!string.IsNullOrWhiteSpace(request.EntityType)
                && !string.IsNullOrWhiteSpace(change.EntityType)
                && !string.Equals(change.EntityType, request.EntityType, StringComparison.OrdinalIgnoreCase))
            {
                errors.Add("All changes must match EntityType.");
            }
        }

        return errors;
    }

    private static void ValidateChange(SyncChange change, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(change.EntityType))
        {
            errors.Add("Change.EntityType is required.");
        }

        if (string.IsNullOrWhiteSpace(change.EntityId))
        {
            errors.Add("Change.EntityId is required.");
        }

        if (string.IsNullOrWhiteSpace(change.Version))
        {
            errors.Add("Change.Version is required.");
        }
    }
}
