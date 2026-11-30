<script lang="ts">
    import Button from '$lib/components/base/Button.svelte';
    import Card from '$lib/components/base/Card.svelte';
    import MonacoEditor, {type LspProviders} from '$lib/components/MonacoEditor.svelte';
    import Select from '$lib/components/base/Select.svelte';
    import Tree, {type TreeNode} from '$lib/components/base/Tree.svelte';
    import {getScriptState} from '$lib/state/scriptState.svelte';
    import {Check, Trash} from '@lucide/svelte';
    import {
        deleteScript, formatScriptCode, getKnownEvents,
        getScriptCompletions,
        getScriptDiagnostics,
        getScriptHover, getScriptQuickActions, invokeManualTrigger,
        saveScript,
        type UserScript
    } from '$lib/api';
    import {toast} from '$lib/state/toast.svelte';
    import {getModalState, useUnsavedGuard} from '$lib/state/modal.svelte';
    import {onMount} from 'svelte';

    let EventDisplayNames = $state<string[]>([]);

    const scriptState = getScriptState();
    const modal = getModalState();

    let currentScriptName = $state(Object.keys(scriptState.scripts)[0] || '');
    let savedSnapshots = $state<Record<string, string>>({});

    const snapshot = (s?: UserScript) =>
        s ? JSON.stringify({eventKey: s.eventKey, source: s.source, isEnabled: s.isEnabled}) : '';

    let currentScript: UserScript | undefined = $derived(scriptState.scripts[currentScriptName]);
    const isDirty = $derived(
        Object.entries(scriptState.scripts).some(
            ([id, s]) => id in savedSnapshots && snapshot(s) !== savedSnapshots[id]
        )
    );

    useUnsavedGuard(() => isDirty);

    $effect(() => {
        for (const [id, s] of Object.entries(scriptState.scripts)) {
            if (!(id in savedSnapshots)) {
                savedSnapshots[id] = snapshot(s);
            }
        }

        const keys = Object.keys(scriptState.scripts);
        if (keys.length > 0 && (!currentScriptName || !(currentScriptName in scriptState.scripts))) {
            currentScriptName = keys[0];
        }
    });

    async function createScript() {
        const name = crypto.randomUUID().substring(0, 12);
        scriptState.scripts[name] = await scriptState.defaultScriptState('app:manual');
        currentScriptName = name;
    }

    async function saveCurrentScript() {
        await saveScript({
            scriptId: currentScriptName,
            eventKey: currentScript?.eventKey,
            source: currentScript?.source,
            isEnabled: true
        });
        savedSnapshots[currentScriptName] = snapshot(currentScript);
        toast.show('Script saved!', 'success');
    }

    let treeItems = $derived.by<TreeNode[]>(() => {
        const grouped = Object.groupBy(
            Object.entries(scriptState.scripts),
            ([, state]) => state.eventKey || 'Unassigned'
        );

        return Object.entries(grouped).map(([eventKey, entries = []]) => ({
            id: `group-${eventKey}`,
            label: eventKey,
            children: entries.map(([scriptName]) => ({
                id: scriptName,
                label: scriptName
            }))
        }));
    });

    onMount(async () => {
        const res = await getKnownEvents();
        if(res.status === 200)
            EventDisplayNames = res.data;
    });

    async function handleDelete() {
        if (!currentScriptName) return;

        const confirmed = await modal.confirm({
            title: 'Delete Script',
            message: `Delete "${currentScriptName}"? This cannot be undone.`,
            confirmText: 'Delete',
            color: 'error'
        });
        if (!confirmed) return;

        try {
            await deleteScript(currentScriptName);

            delete savedSnapshots[currentScriptName];
            delete scriptState.scripts[currentScriptName];
            currentScriptName = Object.keys(scriptState.scripts).at(-1) || '';
            toast.show('Script deleted.', 'surface');
        } catch (error) {
            console.error('Failed to delete script:', error);
            toast.show('Failed to delete script.', 'error');
        }
    }

    const providers: LspProviders = $derived({
        getCompletions: async (code, position, signal) => {
            if (!currentScript) return [];
            
            const res = await getScriptCompletions({
						eventKey: currentScript.eventKey,
						code: code,
						position: position
					},
					{signal: signal}
			);
            return res.status == 200 ? res.data : [];
        },
        getHover: async (code, position) => {
            if (!currentScript) return null;
            const res = await getScriptHover({eventKey: currentScript.eventKey, code, position});
            return res.status === 200 ? res.data : null;
        },
        getDiagnostics: async (code) => {
            if (!currentScript) return {diagnostics: [], tokens: []};
            const res = await getScriptDiagnostics({eventKey: currentScript.eventKey, code, position: 0});
            return res.status === 200 ? res.data : {diagnostics: [], tokens: []};
        },
        getQuickActions: async (code, startOffset, endOffset) => {
            if (!currentScript) return [];
            const res = await getScriptQuickActions({eventKey: currentScript.eventKey, code, startOffset, endOffset});
            return res.status === 200 ? res.data : [];
        },
        formatCode: async (code, position) => {
            if (!currentScript) return null;
            const res = await formatScriptCode({eventKey: currentScript.eventKey, code, position});
            return res.status === 200 ? res.data : null;
        }
    });
</script>

<svelte:window
        onbeforeunload={(e) => {
		if (isDirty) e.preventDefault();
	}}
/>

<div class="script-container">
    <Card style="height: 100%; overflow: hidden;">
        <div class="script-sidebar">
            <div class="tree-viewport">
                <Tree
                        items={treeItems}
                        activeId={currentScriptName}
                        onSelect={(node) => {
						if (!node.id.startsWith('group-')) {
							currentScriptName = node.id;
						}
					}}
                />
            </div>

            <div class="sidebar-actions">
                <Button fullWidth={true} color="success" onclick={createScript}>Add Script</Button>
            </div>
        </div>
    </Card>

    <Card style="height: 100%; padding: var(--space-2); overflow: hidden;">
        {#if currentScript}
            <div class="editor-layout">
                <div class="editor-toolbar">
                    <label for="event-select" class="toolbar-label">Select Event Stream Target:</label>
                    {#if currentScript.eventKey !== undefined}
                        <Select
                                id="event-select"
                                bind:value={currentScript.eventKey}
                                entries={EventDisplayNames.map((name) => ({ display: name, value: name }))}
                                style="min-width: 10rem;"
                                align="left"
                        />
                    {/if}

                    <Button color="error" icon={Trash} onclick={handleDelete}>Delete</Button>
                    <Button color="success" icon={Check} onclick={saveCurrentScript}>Save</Button>
                    {#if currentScript.isEnabled}
                        <Button color="error" icon={Trash} onclick={() => (currentScript.isEnabled = false)}>
                            Disable
                        </Button>
                    {:else}
                        <Button color="success" icon={Check} onclick={() => (currentScript.isEnabled = true)}>
                            Enable
                        </Button>
                    {/if}
                    {#if currentScript.eventKey == 'app:manual'}
                        <Button color="accent" onclick={async () => await invokeManualTrigger({scriptId: currentScriptName})}>
                            Test Script
                        </Button>
                    {/if}
                </div>

                {#if currentScript.source !== undefined && currentScript.eventKey}
                    <MonacoEditor bind:userScript={currentScript.source} {providers}/>
                {/if}
            </div>
        {:else}
            <div class="empty-state">
                <p>No active scripts. Create or select a script from the sidebar panel to begin editing.</p>
            </div>
        {/if}
    </Card>
</div>

<style>
    .script-container {
        display: grid;
        grid-template-columns: [sidebar] 240px [content] minmax(0, 1fr);
        gap: var(--space-2);
        height: 100%;
    }

    .script-sidebar {
        display: flex;
        flex-direction: column;
        gap: var(--space-3);
        height: 100%;
        padding: var(--space-2);
    }

    .tree-viewport {
        flex-grow: 1;
        overflow-y: auto;
    }

    .sidebar-actions {
        padding-top: var(--space-2);
        margin-top: auto;
        border-top: 1px solid light-dark(var(--neutral-200), var(--neutral-800));
    }

    .editor-layout {
        display: grid;
        grid-template-rows: [header] auto [content] 1fr;
        height: 100%;
    }

    .editor-toolbar {
        display: flex;
        flex-wrap: wrap;
        gap: var(--space-2);
        align-items: center;
        margin-bottom: var(--space-2);
    }

    .toolbar-label {
        font-weight: bold;
        white-space: nowrap;
    }

    .empty-state {
        display: flex;
        flex-wrap: wrap;
        align-items: center;
        justify-content: center;
        height: 100%;
        font-size: 0.9rem;
        color: light-dark(var(--neutral-500), var(--neutral-400-tint));
    }
</style>
