using SyncGateway.Api.Contracts;
using SyncGateway.Api.Validation;
using SyncGateway.Application.Sync;
using SyncGateway.Domain.Sync;

namespace SyncGateway.Tests.Validation;

public sealed class SyncRequestValidatorTests
{
    private readonly SyncRequestValidator validator = new();

    [Fact]
    public void Valid_request_has_no_errors()
    {
        var request = new SyncRequest("order", null, SyncDirection.Push, "correlation-1", new[]
        {
            Change("order", "order-1", "v1")
        });

        Assert.Empty(validator.Validate(request, "tenant-1", "client-1"));
    }

    [Fact]
    public void Missing_request_and_change_identifiers_are_reported()
    {
        var request = new SyncRequest("order", null, SyncDirection.Push, " ", new[]
        {
            Change("", "", "")
        });

        var errors = validator.Validate(request, "tenant-1", "client-1");

        Assert.Equal(new[]
        {
            "CorrelationId is required.",
            "Change.EntityType is required.",
            "Change.EntityId is required.",
            "Change.Version is required."
        }, errors);
    }

    [Fact]
    public void Missing_changes_collection_is_reported_without_throwing()
    {
        var request = new SyncRequest("order", null, SyncDirection.Push, "correlation-1", null!);

        Assert.Equal(new[] { "Changes is required." }, validator.Validate(request, "tenant-1", "client-1"));
    }

    [Fact]
    public void Changes_must_match_requested_entity_type()
    {
        var request = new SyncRequest("order", null, SyncDirection.Push, "correlation-1", new[]
        {
            Change("note", "note-1", "v1")
        });

        Assert.Contains("All changes must match EntityType.",
            validator.Validate(request, "tenant-1", "client-1"));
    }

    [Fact]
    public void Cursor_from_another_client_is_rejected()
    {
        var cursor = SyncCursorToken.Create("tenant-1", "client-a", "order", 12);
        var request = new SyncRequest("order", cursor, SyncDirection.Pull, "correlation-1", Array.Empty<SyncChange>());

        Assert.Contains(
            "Cursor is invalid or does not match this tenant, client, and entity type.",
            validator.Validate(request, "tenant-1", "client-b"));
    }

    [Fact]
    public void Malformed_cursor_is_rejected()
    {
        var request = new SyncRequest("order", "not-a-cursor", SyncDirection.Pull,
            "correlation-1", Array.Empty<SyncChange>());

        Assert.Contains(
            "Cursor is invalid or does not match this tenant, client, and entity type.",
            validator.Validate(request, "tenant-1", "client-1"));
    }

    private static SyncChange Change(string type, string id, string version) => new(
        type, id, version, new Dictionary<string, object?>(), ChangeOperation.Upsert,
        DateTimeOffset.UnixEpoch);
}
