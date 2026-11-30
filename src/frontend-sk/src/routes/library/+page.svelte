<script lang="ts">
	import { onMount } from 'svelte';
	import { Save, CircleAlert, X } from '@lucide/svelte';
	import Card from '$lib/components/base/Card.svelte';
	import Button from '$lib/components/base/Button.svelte';
	import MonacoEditor, { type LspProviders } from '$lib/components/MonacoEditor.svelte';
	import { toast } from '$lib/state/toast.svelte';
	import { useUnsavedGuard } from '$lib/state/modal.svelte';
	import {
		formatLibraryCode,
		getLibraryCode,
		getLibraryCompletions, getLibraryDiagnostics,
		getLibraryHover, getLibraryQuickActions,
		type LibrarySaveErrorResponse,
		saveLibraryCode
	} from "$lib/api";

	let code = $state('');
	let savedCode = $state('');
	let loading = $state(true);
	let saving = $state(false);
	let compileErrors = $state<string[]>([]);

	const isDirty = $derived(!loading && code !== savedCode);
	useUnsavedGuard(() => isDirty);

	const providers: LspProviders = {
		getCompletions: async (source, position, signal) => {
			try {
				const res = await getLibraryCompletions(
						{ code: source, position },
						{ signal }
				);
				return res.status === 200 ? res.data : [];
			} catch (err) {
				if ((err as Error).name !== 'AbortError') console.error(err);
				return [];
			}
		},
		getHover: async (source, position) => {
			const res = await getLibraryHover({ code: source, position });
			return res.status === 200 ? res.data : null;
		},
		getDiagnostics: async (source) => {
			const res = await getLibraryDiagnostics({ code: source, position: 0 });
			return res.status === 200 ? res.data : { diagnostics: [], tokens: [] };
		},
		getQuickActions: async (source, startOffset, endOffset) => {
			const res = await getLibraryQuickActions({
				code: source,
				startOffset,
				endOffset
			});
			return res.status === 200 ? res.data : [];
		},
		formatCode: async (source, position) => {
			const res = await formatLibraryCode({ code: source, position });
			return res.status === 200 ? res.data : null;
		}
	};

	onMount(async () => {
		try {
			const res = await getLibraryCode();
			if (res.status === 200) {
				code = res.data;
				savedCode = code;
			}
		} catch (err) {
			console.error('Failed to load user library:', err);
		} finally {
			loading = false;
		}
	});

	async function saveLibrary() {
		saving = true;
		compileErrors = [];

		try {
			const res = await saveLibraryCode({ code });

			if (res.status === 200) {
				savedCode = code;
				toast.show('Library compiled and saved!', 'success');
				return;
			}

			const data = res.data as LibrarySaveErrorResponse;
			compileErrors = data.errors
		} catch (err) {
			console.error('Failed to save library:', err);
			compileErrors = ['Failed to communicate with server.'];
		} finally {
			saving = false;
		}
	}
</script>

<svelte:head>
	<title>User Library</title>
</svelte:head>

<svelte:window
	onbeforeunload={(e) => {
		if (isDirty) e.preventDefault();
	}}
/>

<div class="library-container">
	<Card class="p-4">
		<div class="header-row">
			<div>
				<h2>User Library</h2>
				<p class="muted">
					Supports classes, records, and extension methods available to all scripts.
				</p>
				<small class="muted"
					>This file is loaded into an assembly included by default into scripts, you can put
					whatever in here.</small
				>
			</div>

			<Button color="success" icon={Save} onclick={saveLibrary} disabled={saving || loading}>
				{saving ? 'Compiling...' : 'Save & Compile Library'}
			</Button>
		</div>
	</Card>

	{#if compileErrors.length > 0}
		<Card color="error" class="p-3">
			<div class="header-row" style="align-items: flex-start;">
				<div>
					<strong>Compilation Failed:</strong>
					<ul class="error-list">
						{#each compileErrors as error, i (i)}
							<li><CircleAlert size={16} /><span>{error}</span></li>
						{/each}
					</ul>
				</div>
				<Button color="transparent" onclick={() => (compileErrors = [])} aria-label="Close">
					<X size={16} />
				</Button>
			</div>
		</Card>
	{/if}

	<Card class="p-2" style="height: 100%; overflow: hidden;">
		{#if loading}
			<div class="loading-state">Loading library...</div>
		{:else}
			<MonacoEditor bind:userScript={code} {providers} />
		{/if}
	</Card>
</div>

<style>
	.library-container {
		display: flex;
		flex-direction: column;
		gap: var(--space-3);
		height: 100%;
	}

	.header-row {
		display: flex;
		flex-wrap: wrap;
		gap: var(--space-3);
		align-items: center;
		justify-content: space-between;
	}

	.muted {
		color: var(--color-text-muted);
	}

	.error-list {
		display: flex;
		flex-direction: column;
		gap: var(--space-1);
		margin-top: var(--space-2);
		list-style-type: '';
	}

	.error-list li {
		display: flex;
		flex-wrap: wrap;
		gap: var(--space-2);
		align-items: center;
	}

	.loading-state {
		display: flex;
		flex-wrap: wrap;
		align-items: center;
		justify-content: center;
		height: 100%;
		color: var(--color-text-muted);
	}
</style>
