<script lang="ts">
	import { X } from '@lucide/svelte';
	import { toast } from '$lib/state/toast.svelte';
	import Button from './Button.svelte';
</script>

<div data-toast-region aria-live="polite">
	{#each toast.items as item (item.id)}
		<output data-color={item.color}>
			<span>{item.message}</span>
			<Button color="transparent" onclick={() => toast.dismiss(item.id)} aria-label="Dismiss">
				<X size={14} />
			</Button>
		</output>
	{/each}
</div>
