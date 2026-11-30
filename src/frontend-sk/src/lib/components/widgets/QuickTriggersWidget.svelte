<script lang="ts">
    import Button from '$lib/components/base/Button.svelte';
    import { getWidgetState, type WidgetInstance } from '$lib/state/widgetState.svelte';

    let { widget }: { widget: WidgetInstance } = $props();
    const widgetState = getWidgetState();

    const triggers = [
        { id: '1-1', label: 'Clear Chat' },
        { id: '1-2', label: 'Trigger Ad' },
        { id: '1-3', label: 'Emergency BRB' },
        { id: '2-1', label: 'Hydrate Alert' },
        { id: '2-2', label: 'Reset Timer' },
        { id: '2-3', label: 'Raid User' },
        { id: '3-1', label: 'Start Subathon' },
        { id: '3-2', label: 'Trigger Clip' },
        { id: '3-3', label: 'Giveaway' }
    ];

    let activeId = $state('3-1');
</script>

<div class="triggers-grid">
    {#each triggers as item}
        <Button
                disabled={widgetState.automationsPaused}
                color={activeId === item.id ? 'accent' : 'surface'}
                class="trigger-btn p-2"
                onclick={() => (activeId = item.id)}
        >
            <span class="hotkey">{item.id}</span>
            <span class="label">{item.label}</span>
        </Button>
    {/each}
</div>

<style>
    .triggers-grid {
        display: grid;
        grid-template-columns: repeat(3, minmax(0, 1fr));
        gap: var(--space-2_5);
        height: 100%;
    }

    .triggers-grid :global(.trigger-btn) {
        position: relative;
        display: flex;
        flex-direction: column;
        align-items: center;
        justify-content: center;
        height: 100%;
        font-size: 0.75rem;
        font-weight: 500;
    }

    .hotkey {
        position: absolute;
        top: var(--space-1_5);
        left: var(--space-2);
        font-size: 0.625rem;
        color: var(--color-text-muted);
    }

    .label {
        text-align: center;
        line-height: 1.2;
    }
</style>
