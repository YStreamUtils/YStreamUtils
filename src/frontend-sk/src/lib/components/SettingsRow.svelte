<script lang="ts">
	import type { Snippet } from 'svelte';

	interface Props {
		title: string;
		description?: string;
		children: Snippet;
	}

	let { title, description = '', children }: Props = $props();
</script>

<div data-setting-row>
	<div>
		<span>{title}</span>
		<span>{description}</span>
	</div>
	<div>
		{@render children()}
	</div>
</div>
