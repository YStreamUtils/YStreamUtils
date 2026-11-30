<script lang="ts">
	import type { InputProps } from '$lib/utils/variant';

	interface Props extends InputProps {
		value?: string | number | null;
	}

	let {
		color = 'surface',
		variant = 'solid',
		customColor = '',
		align = 'center',
		fullWidth = false,
		value = $bindable(''),
		class: className = '',
		...restProps
	}: Props = $props();
</script>

<input
	class={className || undefined}
	bind:value
	data-color={color}
	data-variant={variant}
	data-align={align}
	data-fullwidth={fullWidth || undefined}
	style:--color-custom={color === 'custom' ? customColor : undefined}
	{...restProps}
/>
