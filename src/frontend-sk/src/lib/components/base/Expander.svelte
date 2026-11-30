<script lang="ts">
	import type { LucideProps } from '@lucide/svelte';
	import { ChevronDown } from '@lucide/svelte';
	import type { Component, Snippet } from 'svelte';

	interface Props {
		label?: string;
		icon?: Component<LucideProps> | null;
		children?: Snippet;
		class?: string;
	}

	let { label = 'Menu', icon: Icon, children, class: className = '', ...rest }: Props = $props();
</script>

<details class={className || undefined} {...rest}>
	<summary>
		{#if Icon}
			<span><Icon size={16} /></span>
		{/if}
		<span>{label}</span>
		<span><ChevronDown size={16} /></span>
	</summary>

	<div>
		{@render children?.()}
	</div>
</details>
