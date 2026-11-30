<script lang="ts">
	import type { Snippet } from 'svelte';
	import { X } from '@lucide/svelte';
	import Button from './Button.svelte';

	interface Props {
		open?: boolean;
		title?: string;
		width?: string;
		children?: Snippet;
		footer?: Snippet;
		onclose?: () => void;
	}

	let {
		open = $bindable(false),
		title = '',
		width = '32rem',
		children,
		footer,
		onclose
	}: Props = $props();

	let dialogEl: HTMLDialogElement;

	$effect(() => {
		if (!dialogEl) return;
		if (open && !dialogEl.open) dialogEl.showModal();
		else if (!open && dialogEl.open) dialogEl.close();
	});

	function handleClose() {
		open = false;
		onclose?.();
	}
</script>

<dialog
	bind:this={dialogEl}
	style:--dialog-width={width}
	onclose={handleClose}
	onclick={(e) => {
		if (e.target === dialogEl) dialogEl.close();
	}}
>
	{#if title}
		<header>
			<span>{title}</span>
			<Button color="transparent" onclick={() => dialogEl.close()} aria-label="Close">
				<X size={16} />
			</Button>
		</header>
	{/if}

	<div>
		{@render children?.()}
	</div>

	{#if footer}
		<footer>
			{@render footer()}
		</footer>
	{/if}
</dialog>
