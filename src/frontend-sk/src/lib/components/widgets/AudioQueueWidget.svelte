<script lang="ts">
    import Button from '$lib/components/base/Button.svelte';
    import Progress from '$lib/components/base/Progress.svelte';

    let queue = $state([
        { id: 1, user: 'ViewerOne', text: 'Hydrate check! Drink some water!' },
        { id: 2, user: 'NightOwl', text: 'GG on that last boss fight!' }
    ]);
</script>

<div class="queue-container">
    <div class="queue-items">
        {#each queue as item (item.id)}
            <div class="queue-item p-2">
                <div class="queue-user">{item.user}</div>
                <div class="queue-text">{item.text}</div>
            </div>
        {:else}
            <div class="empty-state p-4">Queue is empty</div>
        {/each}
    </div>

    <div class="queue-footer">
        <Progress value={65} max={100} />
        <div class="queue-controls">
            <Button color="warning" onclick={() => queue.shift()}>Skip</Button>
            <Button color="error" onclick={() => (queue = [])}>Clear</Button>
        </div>
    </div>
</div>

<style>
    .queue-container {
        display: flex;
        flex-direction: column;
        justify-content: space-between;
        height: 100%;
        gap: var(--space-2);
    }

    .queue-items {
        display: flex;
        flex-direction: column;
        gap: var(--space-1_5);
        overflow-y: auto;
    }

    .queue-item {
        border-radius: 0.375rem;
        background-color: light-dark(var(--neutral-100-tint), var(--neutral-900-tint));
        border: 1px solid light-dark(var(--neutral-300-tint), var(--neutral-800-tint));
        font-size: 0.75rem;
    }

    .queue-user {
        font-weight: 600;
        color: var(--color-brand);
    }

    .queue-text {
        color: var(--color-text-muted);
        white-space: nowrap;
        overflow: hidden;
        text-overflow: ellipsis;
    }

    .empty-state {
        font-size: 0.75rem;
        color: var(--color-text-muted);
        text-align: center;
    }

    .queue-footer {
        display: flex;
        flex-direction: column;
        gap: var(--space-2);
        padding-top: var(--space-1);
    }

    .queue-controls {
        display: grid;
        grid-template-columns: repeat(2, minmax(0, 1fr));
        gap: var(--space-2);
    }
</style>
