import { getContext, setContext, type Component } from 'svelte';
import QuickTriggersWidget from '$lib/components/widgets/QuickTriggersWidget.svelte';
import ExecutionFeedWidget from '$lib/components/widgets/ExecutionFeedWidget.svelte';
import AudioQueueWidget from '$lib/components/widgets/AudioQueueWidget.svelte';
import ActiveTimersWidget from '$lib/components/widgets/ActiveTimersWidget.svelte';

export interface WidgetInstance {
    id: string;
    type: string;
    title: string;
    x: number; // 1 to 12
    y: number; // 1+
    w: number; // span 1 to 12
    h: number; // row span (each row = 64px)
}

export interface WidgetDefinition {
    type: string;
    name: string;
    defaultW: number;
    defaultH: number;
    component: Component<any>;
}

export const widgetRegistry: Record<string, WidgetDefinition> = {
    'core.triggers': {
        type: 'core.triggers',
        name: 'Quick Triggers',
        defaultW: 4,
        defaultH: 6,
        component: QuickTriggersWidget
    },
    'core.feed': {
        type: 'core.feed',
        name: 'Live Execution Feed',
        defaultW: 4,
        defaultH: 6,
        component: ExecutionFeedWidget
    },
    'core.queue': {
        type: 'core.queue',
        name: 'TTS Audio Queue',
        defaultW: 4,
        defaultH: 3,
        component: AudioQueueWidget
    },
    'core.timers': {
        type: 'core.timers',
        name: 'Active Timers',
        defaultW: 4,
        defaultH: 3,
        component: ActiveTimersWidget
    }
};

export class WidgetState {
    isEditing = $state(false);
    automationsPaused = $state(false);

    widgets = $state<WidgetInstance[]>([
        { id: 'w-1', type: 'core.triggers', title: 'Quick Triggers', x: 1, y: 1, w: 4, h: 6 },
        { id: 'w-2', type: 'core.feed', title: 'Live Execution Feed', x: 5, y: 1, w: 4, h: 6 },
        { id: 'w-3', type: 'core.queue', title: 'TTS Audio Queue', x: 9, y: 1, w: 4, h: 3 },
        { id: 'w-4', type: 'core.timers', title: 'Active Timers', x: 9, y: 4, w: 4, h: 3 }
    ]);

    addWidget(type: string) {
        const def = widgetRegistry[type];
        if (!def) return;
        const maxY = this.widgets.reduce((max, w) => Math.max(max, w.y + w.h), 1);
        this.widgets.push({
            id: crypto.randomUUID(),
            type: def.type,
            title: def.name,
            x: 1,
            y: maxY,
            w: def.defaultW,
            h: def.defaultH
        });
    }

    removeWidget(id: string) {
        this.widgets = this.widgets.filter((w) => w.id !== id);
    }
}

const WIDGET_STATE_KEY = Symbol('WidgetState');

export function initWidgetState() {
    return setContext(WIDGET_STATE_KEY, new WidgetState());
}

export function getWidgetState() {
    return getContext<WidgetState>(WIDGET_STATE_KEY);
}
