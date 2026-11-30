<script lang="ts">
	import type { Snippet } from 'svelte';

	interface Props {
		id: string;
		width?: string;
		trigger: Snippet;
		content: Snippet<[() => void]>;
	}

	let { id, width = '10rem', trigger, content }: Props = $props();
	let popoverElement: HTMLDivElement;

	const close = () => popoverElement?.hidePopover();
</script>

<div style:display="contents" style:--anchor-id="--anchor-{id}">
	{@render trigger()}
</div>

<div
	bind:this={popoverElement}
	{id}
	popover
	style:--drop-width={width}
	style:--anchor-id="--anchor-{id}"
>
	{@render content(close)}
</div>
