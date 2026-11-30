<script lang="ts">
	import type { Snippet } from 'svelte';

	export interface TabItem {
		id: string;
		label: string;
		content: Snippet;
	}

	interface Props {
		tabs: TabItem[];
		active?: string;
	}

	let { tabs, active = $bindable(tabs[0]?.id ?? '') }: Props = $props();
	let current = $derived(tabs.find((t) => t.id === active) ?? tabs[0]);
</script>

<div data-tabs>
	<div role="tablist">
		{#each tabs as tab (tab.id)}
			<button
				type="button"
				role="tab"
				aria-selected={current?.id === tab.id}
				onclick={() => (active = tab.id)}
			>
				{tab.label}
			</button>
		{/each}
	</div>

	{#if current}
		<div role="tabpanel">
			{@render current.content()}
		</div>
	{/if}
</div>
