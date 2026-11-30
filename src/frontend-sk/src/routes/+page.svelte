<script lang="ts">
    import Card from '$lib/components/base/Card.svelte';
    import Button from '$lib/components/base/Button.svelte';
    import Switch from '$lib/components/base/Switch.svelte';
    import { initWidgetState, widgetRegistry, type WidgetInstance } from '$lib/state/widgetState.svelte';
    import {Plus} from "@lucide/svelte";

    const widgetState = initWidgetState();

    let gridEl: HTMLDivElement;

    let interaction = $state<{
        mode: 'move' | 'resize';
        widget: WidgetInstance;
        startX: number;
        startY: number;
        origX: number;
        origY: number;
        origW: number;
        origH: number;
    } | null>(null);

    function startInteraction(e: PointerEvent, widget: WidgetInstance, mode: 'move' | 'resize') {
        if (!widgetState.isEditing) return;
        e.preventDefault();
        (e.currentTarget as HTMLElement).setPointerCapture(e.pointerId);
        interaction = {
            mode,
            widget,
            startX: e.clientX,
            startY: e.clientY,
            origX: widget.x,
            origY: widget.y,
            origW: widget.w,
            origH: widget.h
        };
    }

    function onPointerMove(e: PointerEvent) {
        if (!interaction || !gridEl) return;
        const rect = gridEl.getBoundingClientRect();
        const colWidth = rect.width / 12;
        const rowHeight = 76; // 64px row + 12px (--space-3) gap

        const deltaCols = Math.round((e.clientX - interaction.startX) / colWidth);
        const deltaRows = Math.round((e.clientY - interaction.startY) / rowHeight);

        if (interaction.mode === 'move') {
            interaction.widget.x = Math.max(1, Math.min(13 - interaction.widget.w, interaction.origX + deltaCols));
            interaction.widget.y = Math.max(1, interaction.origY + deltaRows);
        } else {
            interaction.widget.w = Math.max(2, Math.min(13 - interaction.widget.x, interaction.origW + deltaCols));
            interaction.widget.h = Math.max(2, interaction.origH + deltaRows);
        }
    }

    function endInteraction() {
        interaction = null;
    }
</script>

<div class="dashboard p-5">
    <!-- Top Bar -->
    <header class="top-bar">
        <h1 class="page-title">Mission Control</h1>

        <div class="top-controls">
            <div class="pause-pill p-2">
                <span class="pause-label">Pause All Automations</span>
                <Switch bind:checked={widgetState.automationsPaused} />
            </div>

            <Button
                    color={widgetState.isEditing ? 'success' : 'accent'}
                    onclick={() => (widgetState.isEditing = !widgetState.isEditing)}
            >
                {widgetState.isEditing ? 'Done Editing' : 'Edit Layout'}
            </Button>
        </div>
    </header>

    <!-- Add Widget Toolbar (Edit Mode Only) -->
    {#if widgetState.isEditing}
        <div class="add-toolbar p-3">
            <span class="add-label">Add Widget:</span>
            {#each Object.values(widgetRegistry) as def}
                <Button icon={Plus} color="success" onclick={() => widgetState.addWidget(def.type)}>
                    {def.name}
                </Button>
            {/each}
        </div>
    {/if}

    <!-- 12-Column Placeable Grid -->
    <div
            bind:this={gridEl}
            class="widget-grid"
            class:editing={widgetState.isEditing}
    >
        {#each widgetState.widgets as widget (widget.id)}
            {@const def = widgetRegistry[widget.type]}
            <div
                    class="grid-cell"
                    class:editing={widgetState.isEditing}
                    style="grid-column: {widget.x} / span {widget.w}; grid-row: {widget.y} / span {widget.h};"
            >
                <Card class="widget-card p-3">
                    <!-- Widget Header (Move Handle) -->
                    <div
                            role={widgetState.isEditing ? 'button' : undefined}
                            aria-label="Move {widget.title} widget"
                            onpointerdown={(e) => startInteraction(e, widget, 'move')}
                            onpointermove={onPointerMove}
                            onpointerup={endInteraction}
                            class="widget-header"
                            class:draggable={widgetState.isEditing}
                    >
                        <h2 class="widget-title">{widget.title}</h2>

                        {#if widgetState.isEditing}
                            <button
                                    type="button"
                                    onclick={() => widgetState.removeWidget(widget.id)}
                                    class="remove-btn"
                            >
                                Remove
                            </button>
                        {/if}
                    </div>

                    <!-- Widget Content -->
                    <div class="widget-body">
                        {#if def}
                            {@const WidgetComp = def.component}
                            <WidgetComp {widget} />
                        {/if}
                    </div>

                    <!-- Bottom-Right Resize Handle -->
                    {#if widgetState.isEditing}
                        <button
                                type="button"
                                aria-label="Resize {widget.title} widget"
                                onpointerdown={(e) => startInteraction(e, widget, 'resize')}
                                onpointermove={onPointerMove}
                                onpointerup={endInteraction}
                                class="resize-handle"
                                title="Drag to resize"
                        >
                            <svg viewBox="0 0 12 12" width="12" height="12" fill="currentColor">
                                <path d="M10 2v8H2L10 2z" />
                            </svg>
                        </button>
                    {/if}
                </Card>
            </div>
        {/each}
    </div>
</div>

<style>
    .dashboard {
        display: flex;
        flex-direction: column;
        gap: var(--space-4);
        height: 100%;
        overflow-y: auto;
        color: var(--color-text);
    }

    .top-bar {
        display: flex;
        flex-wrap: wrap;
        align-items: center;
        justify-content: space-between;
        gap: var(--space-4);
    }

    .page-title {
        margin: var(--space-0);
        font-size: 1.25rem;
        font-weight: 600;
    }

    .top-controls {
        display: flex;
        align-items: center;
        gap: var(--space-4);
    }

    .pause-pill {
        display: flex;
        align-items: center;
        gap: var(--space-2_5);
        border-radius: 0.5rem;
        background-color: light-dark(var(--neutral-100-tint), var(--neutral-900-tint));
        border: 1px solid light-dark(var(--neutral-300-tint), var(--neutral-700-tint));
    }

    .pause-label {
        font-size: 0.75rem;
        color: var(--color-text-muted);
    }

    .add-toolbar {
        display: flex;
        flex-wrap: wrap;
        align-items: center;
        gap: var(--space-2);
        border-radius: 0.5rem;
        background-color: color-mix(in srgb, var(--color-brand) 12%, transparent);
        border: 1px solid color-mix(in srgb, var(--color-brand) 40%, transparent);
    }

    .add-label {
        font-size: 0.75rem;
        font-weight: 500;
        color: var(--color-text);
        margin-right: var(--space-2);
    }

    .widget-grid {
        display: grid;
        grid-template-columns: repeat(12, minmax(0, 1fr));
        grid-auto-rows: 64px;
        gap: var(--space-3);
        position: relative;
    }

    .widget-grid.editing {
        background-image: radial-gradient(color-mix(in srgb, var(--color-brand) 35%, transparent) 1px, transparent 1px);
        background-size: 24px 24px;
    }

    .grid-cell {
        position: relative;
        height: 100%;
        border-radius: 0.75rem;
    }

    .grid-cell.editing {
        outline: 1px solid color-mix(in srgb, var(--color-brand) 60%, transparent);
    }

    .grid-cell :global(.widget-card) {
        display: flex;
        flex-direction: column;
        height: 100%;
        overflow: hidden;
        box-sizing: border-box;
    }

    .widget-header {
        display: flex;
        align-items: center;
        justify-content: space-between;
        margin-bottom: var(--space-2_5);
        user-select: none;
    }

    .widget-header.draggable {
        cursor: grab;
    }

    .widget-header.draggable:active {
        cursor: grabbing;
    }

    .widget-title {
        margin: var(--space-0);
        font-size: 0.875rem;
        font-weight: 500;
        color: var(--color-text);
    }

    .remove-btn {
        font-family: inherit;
        font-size: 0.75rem;
        color: var(--color-error);
        background-color: color-mix(in srgb, var(--color-error) 15%, transparent);
        border: none;
        border-radius: 0.25rem;
        padding: var(--space-0_5) var(--space-2);
        cursor: pointer;
    }

    .remove-btn:hover {
        background-color: color-mix(in srgb, var(--color-error) 25%, transparent);
    }

    .widget-body {
        flex: 1;
        min-height: 0;
    }

    .resize-handle {
        position: absolute;
        bottom: var(--space-1);
        right: var(--space-1);
        width: 16px;
        height: 16px;
        padding: var(--space-0_5);
        display: flex;
        align-items: flex-end;
        justify-content: flex-end;
        color: var(--color-brand);
        background: transparent;
        border: none;
        cursor: nwse-resize;
    }
</style>
