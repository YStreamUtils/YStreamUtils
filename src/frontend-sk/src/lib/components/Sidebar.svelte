<script lang="ts">
	import Button from '$lib/components/base/Button.svelte';
	import { House, Tv, Settings, FileTerminal, Puzzle, Library } from '@lucide/svelte';
	import { sidebar } from '$lib/state/navigation.svelte';
	import { goto } from '$app/navigation';
	import { page } from '$app/state';
	import { resolve } from '$app/paths';
	import type { RouteId } from '$app/types';
</script>

<aside id="sidebar">
	<nav>
		{@render navButton(House, '/', 'Home')}
		{@render navButton(Tv, '/stream', 'Stream')}
		{@render navButton(FileTerminal, '/script', 'Script')}
		{@render navButton(Library, '/library', 'Library')}
	</nav>

	<nav>
		{@render navButton(Puzzle, '/plugin', 'Plugins')}
		{@render navButton(Settings, '/settings', 'Settings')}
	</nav>
</aside>

{#snippet navButton(icon: typeof House, path: RouteId, title: string)}
	{@const resolvedPath = resolve(path)}

	<Button
		color="transparent"
		align="left"
		{icon}
		fullWidth={true}
		active={page.url.pathname === resolvedPath}
		onclick={() => goto(resolvedPath)}
	>
		<p class:hidden={!sidebar.isOpen}>{title}</p>
	</Button>
{/snippet}
