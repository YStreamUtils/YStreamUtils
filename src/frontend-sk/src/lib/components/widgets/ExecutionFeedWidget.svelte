<script lang="ts">
    import Badge from '$lib/components/base/Badge.svelte';
    import Button from '$lib/components/base/Button.svelte';

    let logs = $state([
        { id: 1, time: '21:34:11', action: 'Hydrate Alert ->', status: 'success' },
        { id: 2, time: '21:34:02', action: 'Set Scene: Game ->', status: 'failed' },
        { id: 3, time: '21:34:00', action: 'Set Scene: Chat ->', status: 'success' },
        { id: 4, time: '21:33:55', action: 'YouTube: Sub Alert ->', status: 'success' },
        { id: 5, time: '21:33:41', action: 'Discord: Go Live ->', status: 'success' }
    ]);

    function retry(id: number) {
        const entry = logs.find((l) => l.id === id);
        if (entry) entry.status = 'success';
    }
</script>

<div class="feed-list">
    {#each logs as log (log.id)}
        <div class="feed-row p-2">
            <div class="feed-info">
                <span class="timestamp">[{log.time}]</span>
                <span class="action-text">{log.action}</span>
            </div>

            <div class="feed-actions">
                {#if log.status === 'failed'}
                    <Badge color="error">Failed</Badge>
                    <Button color="warning" onclick={() => retry(log.id)}>Retry</Button>
                {:else}
                    <Badge color="success">Success</Badge>
                {/if}
            </div>
        </div>
    {/each}
</div>

<style>
    .feed-list {
        display: flex;
        flex-direction: column;
        gap: var(--space-2);
        height: 100%;
        overflow-y: auto;
        padding-right: var(--space-1);
    }

    .feed-row {
        display: flex;
        align-items: center;
        justify-content: space-between;
        gap: var(--space-2);
        border-radius: 0.375rem;
        background-color: light-dark(var(--neutral-100-tint), var(--neutral-900-tint));
        border: 1px solid light-dark(var(--neutral-300-tint), var(--neutral-800-tint));
        font-size: 0.75rem;
    }

    .feed-info {
        display: flex;
        align-items: center;
        gap: var(--space-2);
        min-width: 0;
    }

    .timestamp {
        color: var(--color-text-muted);
        flex-shrink: 0;
    }

    .action-text {
        color: var(--color-text);
        white-space: nowrap;
        overflow: hidden;
        text-overflow: ellipsis;
    }

    .feed-actions {
        display: flex;
        align-items: center;
        gap: var(--space-1_5);
        flex-shrink: 0;
    }
</style>
