<script lang="ts">
	import { onMount } from 'svelte';
	import { marked } from 'marked';
	import { downloadAndInstallPlugin, fetchAllRegistryPlugins, getInstalledPlugins } from '$lib/api';
	import type { PluginManifest } from '$lib/api';
	import Card from '$lib/components/base/Card.svelte';
	import Button from '$lib/components/base/Button.svelte';
	import Input from '$lib/components/base/Input.svelte';
	import Dialog from '$lib/components/base/Dialog.svelte';
	import Badge from '$lib/components/base/Badge.svelte';
	import SchemaForm, { type JsonSchemaProperty } from '$lib/components/base/SchemaForm.svelte';
	import { toast } from '$lib/state/toast.svelte';

	let plugins = $state<PluginManifest[]>([]);
	let installedMap = $state<Record<string, PluginManifest>>({});
	let selectedPlugin = $state<PluginManifest | null>(null);
	let activeTab = $state<'installed' | 'get'>('installed');
	let searchQuery = $state('');
	let loadingList = $state(true);
	let installStatus = $state<Record<string, string>>({});

	let docsOpen = $state(false);
	let docTab = $state<'readme' | 'changelog'>('readme');
	let readmeHtml = $state('');

	let settingsOpen = $state(false);
	let settingsSchema = $state<JsonSchemaProperty | null>(null);
	let settingsData = $state<object>({});
	let settingsStatus = $state<'idle' | 'loading' | 'saving' | 'error'>('idle');
	let settingsError = $state('');

	const normalizeName = (name: string) => name.replaceAll('-', '_').toLowerCase();
	const formatVersion = (v?: string) => (v ? `v${v.replace(/^v/i, '')}` : '—');

	function compareVersions(remote: string, local: string): number {
		const parse = (v: string) =>
			v
				.replace(/^v/i, '')
				.split(/[.-]/)
				.map((p) => (/^\d+$/.test(p) ? Number(p) : p));
		const [a, b] = [parse(remote), parse(local)];
		for (let i = 0; i < Math.max(a.length, b.length); i++) {
			const [l, r] = [a[i] ?? 0, b[i] ?? 0];
			if (l === r) continue;
			if (typeof l === 'number' && typeof r === 'number') return l > r ? 1 : -1;
			return String(l).localeCompare(String(r)) > 0 ? 1 : -1;
		}
		return 0;
	}

	let registryByNormalizedName = $derived(
		Object.fromEntries(plugins.map((p) => [normalizeName(p.name), p]))
	);

	let installedRows = $derived(
		Object.entries(installedMap).map(([key, local]) => {
			const remote = registryByNormalizedName[key];
			return {
				key,
				local,
				remote,
				updateAvailable: remote ? compareVersions(remote.version, local.version) > 0 : false
			};
		})
	);

	let updateCount = $derived(installedRows.filter((r) => r.updateAvailable).length);

	let filteredMarketplacePlugins = $derived.by(() => {
		const q = searchQuery.trim().toLowerCase();
		if (!q) return plugins;
		return plugins.filter(
			(p) =>
				p.name.toLowerCase().includes(q) ||
				p.documentation?.description?.toLowerCase().includes(q) ||
				p.authors?.some((a) => a.toLowerCase().includes(q))
		);
	});

	onMount(() => Promise.all([refreshRegistry(), refreshInstalled()]));

	async function refreshInstalled() {
		const res = await getInstalledPlugins();
		if (res?.data) {
			installedMap = Object.fromEntries(res.data.map((p) => [normalizeName(p.name), p]));
		}
	}

	async function refreshRegistry() {
		loadingList = true;
		try {
			const result = await fetchAllRegistryPlugins();
			if (result.status === 200 && result.data) plugins = result.data;
		} catch (err) {
			console.error(err);
		} finally {
			loadingList = false;
		}
	}

	async function openDocs(plugin: PluginManifest) {
		selectedPlugin = plugin;
		docsOpen = true;
		await switchDocTab('readme');
	}

	async function switchDocTab(tab: 'readme' | 'changelog') {
		docTab = tab;
		if (!selectedPlugin) return;
		readmeHtml = 'Loading...';

		const fileName = tab === 'readme' ? 'README.md' : 'CHANGELOG.md';
		for (const branch of ['refs/heads/main', 'refs/heads/master']) {
			try {
				const res = await fetch(
					`https://raw.githubusercontent.com/${selectedPlugin.source.owner}/${selectedPlugin.source.repository}/${branch}/${fileName}`
				);
				if (res.ok) {
					readmeHtml = await marked.parse(await res.text());
					return;
				}
			} catch {
				// Try next default branch
			}
		}
		readmeHtml = `No ${fileName} found.`;
	}

	async function openSettings(plugin: PluginManifest) {
		selectedPlugin = plugin;
		settingsOpen = true;
		settingsSchema = null;
		settingsData = {};
		settingsError = '';
		settingsStatus = 'loading';

		const q = encodeURIComponent(plugin.name);
		try {
			const [schemaRes, dataRes] = await Promise.all([
				fetch(`/api/plugins/settings/schema?pluginName=${q}`),
				fetch(`/api/plugins/settings?pluginName=${q}`)
			]);
			if (!schemaRes.ok || !dataRes.ok) throw new Error('Failed to load plugin settings.');

			const rawSchema = await schemaRes.json();
			settingsSchema = typeof rawSchema === 'string' ? JSON.parse(rawSchema) : rawSchema;
			settingsData = (await dataRes.json()) ?? {};
			settingsStatus = 'idle';
		} catch (err) {
			settingsError = err instanceof Error ? err.message : 'Error loading settings.';
			settingsStatus = 'error';
		}
	}

	async function saveSettings(e: SubmitEvent) {
		e.preventDefault();
		if (!selectedPlugin) return;
		settingsStatus = 'saving';
		settingsError = '';

		try {
			const res = await fetch(
				`/api/plugins/settings?pluginName=${encodeURIComponent(selectedPlugin.name)}`,
				{
					method: 'POST',
					headers: { 'Content-Type': 'application/json' },
					body: JSON.stringify(settingsData)
				}
			);
			if (!res.ok) throw new Error('Failed to save settings.');
			settingsStatus = 'idle';
			settingsOpen = false;
			toast.show(`${selectedPlugin.name} settings saved!`, 'success');
		} catch (err) {
			settingsError = err instanceof Error ? err.message : 'Error saving settings.';
			settingsStatus = 'error';
		}
	}

	async function installPlugin(plugin: PluginManifest) {
		installStatus[plugin.name] = 'installing';
		try {
			const res = await downloadAndInstallPlugin(plugin);
			if (res.status !== 200) throw new Error(`Install failed: ${res.status}`);
			await refreshInstalled();
			installStatus[plugin.name] = '';
			toast.show(`Installed ${plugin.name}!`, 'success');
		} catch (err) {
			console.error(err);
			installStatus[plugin.name] = 'error';
			toast.show(`Failed to install ${plugin.name}`, 'error');
		}
	}
</script>

<div class="marketplace-container">
	<div class="row-between">
		<h2>Plugin Marketplace</h2>
		<Button
			onclick={() => Promise.all([refreshRegistry(), refreshInstalled()])}
			disabled={loadingList}
		>
			Refresh
		</Button>
	</div>

	<div class="row-gap" role="tablist">
		<Button
			role="tab"
			aria-selected={activeTab === 'installed'}
			color={activeTab === 'installed' ? 'accent' : 'surface'}
			onclick={() => (activeTab = 'installed')}
		>
			Installed ({installedRows.length}){#if updateCount > 0}
				· {updateCount} update{updateCount === 1 ? '' : 's'}{/if}
		</Button>
		<Button
			role="tab"
			aria-selected={activeTab === 'get'}
			color={activeTab === 'get' ? 'accent' : 'surface'}
			onclick={() => (activeTab = 'get')}
		>
			Get ({plugins.length})
		</Button>
	</div>

	{#if activeTab === 'installed'}
		{#if installedRows.length === 0}
			<p class="muted">No plugins installed yet. Switch to the "Get" tab to browse plugins.</p>
		{:else}
			<Card style="overflow-x: auto;">
				<table>
					<thead>
						<tr>
							<th>Plugin</th>
							<th>Authors</th>
							<th>Current Version</th>
							<th>Latest Version</th>
							<th>Actions</th>
						</tr>
					</thead>
					<tbody>
						{#each installedRows as row (row.key)}
							{@const targetManifest = row.remote ?? row.local}
							<tr>
								<td>
									<strong>{row.local.name}</strong>
									{#if row.local.documentation?.description}
										<div class="muted">{row.local.documentation.description}</div>
									{/if}
								</td>
								<td class="muted">{row.local.authors?.join(', ') || '—'}</td>
								<td><Badge>{formatVersion(row.local.version)}</Badge></td>
								<td>
									{#if row.remote}
										<Badge color={row.updateAvailable ? 'warning' : 'success'}>
											{formatVersion(row.remote.version)}
										</Badge>
									{:else}
										<span class="muted">Not in registry</span>
									{/if}
								</td>
								<td>
									<div class="row-gap">
										<Button onclick={() => openDocs(targetManifest)}>Docs</Button>
										<Button onclick={() => openSettings(row.local)}>Settings</Button>
										{#if row.remote && row.updateAvailable}
											<Button
												onclick={() => installPlugin(row.remote!)}
												disabled={installStatus[row.remote.name] === 'installing'}
												color={installStatus[row.remote.name] === 'error' ? 'error' : 'warning'}
											>
												{installStatus[row.remote.name] === 'installing'
													? 'Updating...'
													: `Update to ${formatVersion(row.remote.version)}`}
											</Button>
										{:else}
											<Badge color="success">Up to date</Badge>
										{/if}
									</div>
								</td>
							</tr>
						{/each}
					</tbody>
				</table>
			</Card>
		{/if}
	{:else}
		<Input
			type="search"
			style="max-width: 25rem;"
			align="left"
			bind:value={searchQuery}
			placeholder="Search plugins by name, description, or author..."
		/>

		{#if loadingList}
			<p class="muted">Loading registries...</p>
		{:else if filteredMarketplacePlugins.length === 0}
			<p class="muted">No plugins match your search.</p>
		{:else}
			<div class="plugins-list">
				{#each filteredMarketplacePlugins as plugin (plugin.name)}
					{@const localPlugin =
						installedMap[normalizeName(plugin.name)] ?? installedMap[plugin.name]}
					{@const updateAvailable = localPlugin
						? compareVersions(plugin.version, localPlugin.version) > 0
						: false}

					<Card style="max-width: 24rem; padding: var(--space-4);">
						<div class="plugin-card">
							<div class="row-gap">
								<strong>{plugin.name}</strong>
								<Badge>{formatVersion(plugin.version)}</Badge>
								{#if localPlugin && updateAvailable}
									<span class="muted">(installed: {formatVersion(localPlugin.version)})</span>
								{/if}
							</div>
							<p>{plugin.documentation?.description || 'No description available.'}</p>
							<small class="muted">By {plugin.authors?.join(', ')}</small>

							<div class="row-gap" style="padding-top: var(--space-2);">
								<Button onclick={() => openDocs(plugin)}>View Docs</Button>

								{#if updateAvailable}
									<Button
										onclick={() => installPlugin(plugin)}
										disabled={installStatus[plugin.name] === 'installing'}
										color={installStatus[plugin.name] === 'error' ? 'error' : 'warning'}
									>
										{installStatus[plugin.name] === 'installing'
											? 'Updating...'
											: `Update (${formatVersion(plugin.version)})`}
									</Button>
								{:else if localPlugin}
									<Badge color="success">Installed</Badge>
								{:else}
									<Button
										onclick={() => installPlugin(plugin)}
										disabled={installStatus[plugin.name] === 'installing'}
										color={installStatus[plugin.name] === 'error' ? 'error' : 'surface'}
									>
										{installStatus[plugin.name] === 'installing' ? 'Installing...' : 'Install'}
									</Button>
								{/if}
							</div>
						</div>
					</Card>
				{/each}
			</div>
		{/if}
	{/if}
</div>

<Dialog bind:open={docsOpen} title={`${selectedPlugin?.name ?? ''} Documentation`} width="38rem">
	<div class="row-gap" style="margin-bottom: var(--space-3);">
		<Button
			color={docTab === 'readme' ? 'accent' : 'surface'}
			onclick={() => switchDocTab('readme')}
		>
			README
		</Button>
		<Button
			color={docTab === 'changelog' ? 'accent' : 'surface'}
			onclick={() => switchDocTab('changelog')}
		>
			CHANGELOG
		</Button>
	</div>
	<!-- eslint-disable-next-line svelte/no-at-html-tags -->
	<div>{@html readmeHtml}</div>
</Dialog>

<Dialog bind:open={settingsOpen} title={`${selectedPlugin?.name ?? ''} Settings`} width="34rem">
	{#if settingsStatus === 'loading'}
		<p class="muted">Loading settings...</p>
	{:else if settingsSchema && Object.keys(settingsSchema.properties ?? {}).length === 0}
		<p class="muted">This plugin has no configurable settings.</p>
	{:else if settingsSchema}
		<form id="plugin-settings-form" onsubmit={saveSettings}>
			<SchemaForm schema={settingsSchema} bind:data={settingsData} />
			{#if settingsStatus === 'error'}
				<p style="color: var(--color-error);">{settingsError}</p>
			{/if}
		</form>
	{:else if settingsStatus === 'error'}
		<p style="color: var(--color-error);">{settingsError}</p>
	{/if}

	{#snippet footer()}
		<Button color="surface" onclick={() => (settingsOpen = false)}>Close</Button>
		{#if settingsSchema && Object.keys(settingsSchema.properties ?? {}).length > 0}
			<Button
				type="submit"
				form="plugin-settings-form"
				color="accent"
				disabled={settingsStatus === 'saving'}
			>
				{settingsStatus === 'saving' ? 'Saving...' : 'Save Settings'}
			</Button>
		{/if}
	{/snippet}
</Dialog>

<style>
	.marketplace-container {
		display: flex;
		flex-direction: column;
		gap: var(--space-4);
	}

	.row-between {
		display: flex;
		flex-wrap: wrap;
		gap: var(--space-4);
		align-items: center;
		justify-content: space-between;
	}

	.row-gap {
		display: flex;
		flex-wrap: wrap;
		gap: var(--space-2);
		align-items: center;
	}

	.plugins-list {
		display: flex;
		flex-wrap: wrap;
		gap: var(--space-4);
	}

	.plugin-card {
		display: flex;
		flex-direction: column;
		gap: var(--space-2);
	}

	.muted {
		font-weight: 300;
		color: var(--color-text-muted);
	}
</style>
