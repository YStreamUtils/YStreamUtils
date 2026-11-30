<script lang="ts">
	import type { HTMLInputAttributes } from 'svelte/elements';

	interface Props extends Omit<HTMLInputAttributes, 'type'> {
		checked?: boolean;
	}

	let { checked = $bindable(false), ...restProps }: Props = $props();
</script>

<input type="checkbox" role="switch" bind:checked {...restProps} />
