using SyncGateway.Application.Sync;
using SyncGateway.Domain.Sync;
using SyncGateway.Infrastructure.Sync;

namespace SyncGateway.Tests.Sync;

public sealed class InMemorySyncEngineTests
{
    [Fact]
    public async Task Push_then_pull_returns_the_change_for_the_same_tenant()
    {
        var engine = CreateEngine();
        var tenant = $"tenant-{Guid.NewGuid():N}";
        var change = Change("order", "order-1", "v1");

        var push = await engine.SyncAsync(Command(tenant, SyncDirection.Push, change), default);
        var pull = await engine.SyncAsync(Command(tenant, SyncDirection.Pull), default);

        Assert.Equal(1, push.AppliedChanges);
        Assert.Empty(push.OutboundChanges);
        Assert.Equal(change, Assert.Single(pull.OutboundChanges) with { Payload = change.Payload });
    }

    [Fact]
    public async Task Stores_are_isolated_by_tenant()
    {
        var engine = CreateEngine();
        var suffix = Guid.NewGuid().ToString("N");
        await engine.SyncAsync(Command($"tenant-a-{suffix}", SyncDirection.Push,
            Change("order", "order-1", "v1")), default);

        var otherTenant = await engine.SyncAsync(
            Command($"tenant-b-{suffix}", SyncDirection.Pull), default);

        Assert.Empty(otherTenant.OutboundChanges);
    }

    [Fact]
    public async Task Conflicting_upsert_keeps_the_existing_version()
    {
        var engine = CreateEngine();
        var tenant = $"tenant-{Guid.NewGuid():N}";
        await engine.SyncAsync(Command(tenant, SyncDirection.Push,
            Change("order", "order-1", "v1")), default);

        var conflict = await engine.SyncAsync(Command(tenant, SyncDirection.Push,
            Change("order", "order-1", "v2")), default);
        var pull = await engine.SyncAsync(Command(tenant, SyncDirection.Pull), default);

        Assert.Equal(0, conflict.AppliedChanges);
        Assert.Collection(conflict.Conflicts, item =>
        {
            Assert.Equal("v2", item.ClientVersion);
            Assert.Equal("v1", item.ServerVersion);
            Assert.Equal("server_wins", item.Resolution);
        });
        Assert.Equal("v1", Assert.Single(pull.OutboundChanges).Version);
    }

    [Fact]
    public async Task Engine_instances_do_not_share_hidden_storage_state()
    {
        var writer = CreateEngine();
        var reader = CreateEngine();
        var tenant = $"tenant-{Guid.NewGuid():N}";
        await writer.SyncAsync(Command(tenant, SyncDirection.Push,
            Change("order", "order-1", "v1")), default);

        var pull = await reader.SyncAsync(Command(tenant, SyncDirection.Pull), default);

        Assert.Empty(pull.OutboundChanges);
    }

    [Fact]
    public async Task Delete_removes_an_existing_change_and_counts_as_applied()
    {
        var engine = CreateEngine();
        var tenant = $"tenant-{Guid.NewGuid():N}";
        await engine.SyncAsync(Command(tenant, SyncDirection.Push,
            Change("order", "order-1", "v1")), default);
        var deletion = Change("order", "order-1", "v2") with
        {
            Operation = ChangeOperation.Delete
        };

        var result = await engine.SyncAsync(
            Command(tenant, SyncDirection.BiDirectional, deletion), default);

        Assert.Equal(1, result.AppliedChanges);
        Assert.Empty(result.Conflicts);
        Assert.Equal(deletion, result.OutboundChanges.Last() with { Payload = deletion.Payload });
    }

    [Fact]
    public async Task Pull_pages_500_changes_and_replays_until_checkpoint_is_saved()
    {
        var engine = CreateEngine();
        await engine.SyncAsync(Command("tenant", SyncDirection.Push,
            Enumerable.Range(1, 500).Select(i => Change("order", i.ToString(), "v1")).ToArray()), default);
        var request = Command("tenant", SyncDirection.Pull);
        var first = await engine.SyncAsync(request, default);
        var replay = await engine.SyncAsync(request, default);
        var second = await engine.SyncAsync(request with { Cursor = first.NextCursor }, default);
        var third = await engine.SyncAsync(request with { Cursor = second.NextCursor }, default);
        var empty = await engine.SyncAsync(request with { Cursor = third.NextCursor }, default);
        Assert.Equal(200, first.OutboundChanges.Count);
        Assert.Equal(first.OutboundChanges, replay.OutboundChanges);
        Assert.Equal(200, ReadCursor(first.NextCursor, "tenant", "client-1", "order"));
        Assert.Equal(200, second.OutboundChanges.Count);
        Assert.Equal(400, ReadCursor(second.NextCursor, "tenant", "client-1", "order"));
        Assert.Equal(100, third.OutboundChanges.Count);
        Assert.Equal(500, ReadCursor(third.NextCursor, "tenant", "client-1", "order"));
        Assert.Empty(empty.OutboundChanges);
        Assert.Equal(500, ReadCursor(empty.NextCursor, "tenant", "client-1", "order"));
        Assert.Equal(500, first.OutboundChanges.Concat(second.OutboundChanges)
            .Concat(third.OutboundChanges).Select(x => x.EntityId).Distinct().Count());
    }

    [Fact]
    public async Task Push_does_not_advance_the_pull_checkpoint()
    {
        var result = await CreateEngine().SyncAsync(Command("tenant", SyncDirection.Push,
            Change("order", "1", "v1")), default);
        Assert.Equal(0, ReadCursor(result.NextCursor, "tenant", "client-1", "order"));
    }

    [Fact]
    public async Task Cursors_are_independent_per_client_and_entity_type()
    {
        var engine = CreateEngine();
        const string tenant = "tenant";
        await engine.SyncAsync(ScopedCommand(tenant, "writer", "order", SyncDirection.Push,
            changes: new[] { Change("order", "order-1", "v1") }), default);
        await engine.SyncAsync(ScopedCommand(tenant, "writer", "note", SyncDirection.Push,
            changes: new[] { Change("note", "note-1", "v1") }), default);
        await engine.SyncAsync(ScopedCommand(tenant, "writer", "order", SyncDirection.Push,
            changes: new[] { Change("order", "order-2", "v1") }), default);

        var orderRequest = ScopedCommand(tenant, "client-a", "order", SyncDirection.Pull);
        var noteRequest = ScopedCommand(tenant, "client-a", "note", SyncDirection.Pull);
        var clientOrderRequest = ScopedCommand(tenant, "client-b", "order", SyncDirection.Pull);

        var orders = await engine.SyncAsync(orderRequest, default);
        var notes = await engine.SyncAsync(noteRequest, default);
        var clientOrders = await engine.SyncAsync(clientOrderRequest, default);

        Assert.Equal(new[] { "order-1", "order-2" }, orders.OutboundChanges.Select(x => x.EntityId));
        Assert.Equal("note", Assert.Single(notes.OutboundChanges).EntityType);
        Assert.Equal(orders.OutboundChanges, clientOrders.OutboundChanges);
        Assert.NotEqual(orders.NextCursor, clientOrders.NextCursor);
        Assert.NotEqual(orders.NextCursor, notes.NextCursor);

        await Assert.ThrowsAsync<ArgumentException>(() => engine.SyncAsync(
            clientOrderRequest with { Cursor = orders.NextCursor }, default));
        await Assert.ThrowsAsync<ArgumentException>(() => engine.SyncAsync(
            orderRequest with { EntityType = "note", Cursor = orders.NextCursor }, default));
    }

    [Fact]
    public async Task Filtered_feed_advances_cursor_across_entries_for_other_entities()
    {
        var engine = CreateEngine();
        const string tenant = "tenant";
        await engine.SyncAsync(Command(tenant, SyncDirection.Push, Change("note", "note-1", "v1")), default);
        await engine.SyncAsync(Command(tenant, SyncDirection.Push, Change("order", "order-1", "v1")), default);

        var pull = await engine.SyncAsync(
            ScopedCommand(tenant, "client-1", "order", SyncDirection.Pull), default);

        Assert.Equal("order", Assert.Single(pull.OutboundChanges).EntityType);
        Assert.Equal(2, ReadCursor(pull.NextCursor, tenant, "client-1", "order"));
    }

    private static SyncCommand Command(
        string tenant,
        SyncDirection direction,
        params SyncChange[] changes) =>
        ScopedCommand(tenant, "client-1", changes.FirstOrDefault()?.EntityType ?? "order", direction,
            changes: changes);

    private static SyncCommand ScopedCommand(
        string tenant,
        string client,
        string entityType,
        SyncDirection direction,
        string? cursor = null,
        params SyncChange[] changes) =>
        new(tenant, client, entityType, cursor, changes, direction, "correlation-1");

    private static long ReadCursor(string cursor, string tenant, string client, string entityType)
    {
        Assert.True(SyncCursorToken.TryRead(cursor, tenant, client, entityType, out var sequence));
        return sequence;
    }

    private static InMemorySyncEngine CreateEngine() =>
        new(new InMemorySyncChangeStore());

    private static SyncChange Change(string type, string id, string version) => new(
        type, id, version, new Dictionary<string, object?>(), ChangeOperation.Upsert,
        DateTimeOffset.UnixEpoch);
}
