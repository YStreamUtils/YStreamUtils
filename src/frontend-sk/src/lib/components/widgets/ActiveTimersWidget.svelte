<script lang="ts">
    const timers = [
        { name: 'Subathon Countdown', remaining: '04:30:12' },
        { name: 'Hydrate Reminder', remaining: '00:14:29' },
        { name: 'Discord Promo', remaining: '00:28:05' }
    ];
</script>

<div class="timers-list">
    {#each timers as timer}
        <div class="timer-row p-2">
            <span class="timer-name">{timer.name}</span>
            <span class="timer-value">{timer.remaining}</span>
        </div>
    {/each}
</div>

<style>
    .timers-list {
        display: flex;
        flex-direction: column;
        gap: var(--space-2);
        height: 100%;
        overflow-y: auto;
    }

    .timer-row {
        display: flex;
        align-items: center;
        justify-content: space-between;
        border-radius: 0.375rem;
        background-color: light-dark(var(--neutral-100-tint), var(--neutral-900-tint));
        border: 1px solid light-dark(var(--neutral-300-tint), var(--neutral-800-tint));
        font-size: 0.75rem;
    }

    .timer-name {
        color: var(--color-text);
        white-space: nowrap;
        overflow: hidden;
        text-overflow: ellipsis;
    }

    .timer-value {
        font-weight: 600;
        color: var(--color-brand);
    }
</style>
