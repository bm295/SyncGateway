using SyncGateway.Application.Abstractions;
using SyncGateway.Application.Sync;
using SyncGateway.Domain.Sync;

namespace SyncGateway.Infrastructure.Sync;

public sealed class InMemorySyncEngine : ISyncEngine
{
    private readonly ISyncChangeStore store;

    public InMemorySyncEngine(ISyncChangeStore store)
    {
        this.store = store;
    }

    public async Task<SyncResult> SyncAsync(SyncCommand command, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!SyncCursorToken.TryRead(
                command.Cursor,
                command.TenantId,
                command.ClientId,
                command.EntityType,
                out var sequence))
        {
            throw new ArgumentException(
                "Cursor is invalid or does not match this tenant, client, and entity type.",
                nameof(command));
        }

        var conflicts = new List<SyncConflict>();
        var appliedChanges = 0;

        if (command.Direction is SyncDirection.Push or SyncDirection.BiDirectional)
        {
            foreach (var change in command.Changes)
            {
                if (!string.Equals(change.EntityType, command.EntityType, StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("All changes must match the command entity type.", nameof(command));

                var existing = await store.GetAsync(
                    command.TenantId, change.EntityType, change.EntityId, cancellationToken);
                if (existing is not null
                    && existing.Version != change.Version
                    && change.Operation == ChangeOperation.Upsert)
                {
                    conflicts.Add(new SyncConflict(
                        change.EntityType,
                        change.EntityId,
                        change.Version,
                        existing.Version,
                        "server_wins"));
                    continue;
                }

                await store.UpsertAsync(command.TenantId, change, cancellationToken);

                appliedChanges++;
            }
        }

        var batch = command.Direction is SyncDirection.Pull or SyncDirection.BiDirectional
            ? await store.ReadChangesAsync(command.TenantId, command.EntityType, sequence, 200, cancellationToken)
            : new SyncChangeBatch(sequence, Array.Empty<SyncChange>());
        var outboundChanges = batch.Changes;
        var serverTimestampUtc = DateTimeOffset.UtcNow;
        var nextCursor = SyncCursorToken.Create(
            command.TenantId, command.ClientId, command.EntityType, batch.NextSequence);

        return new SyncResult(
            CorrelationId: command.CorrelationId,
            NextCursor: nextCursor,
            AppliedChanges: appliedChanges,
            OutboundChanges: outboundChanges,
            Conflicts: conflicts,
            ServerTimestampUtc: serverTimestampUtc);
    }
}
