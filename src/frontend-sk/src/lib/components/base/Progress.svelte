<script lang="ts">
	import type { ProgressProps } from '$lib/utils/variant';

	let {
		color = 'accent',
		variant = 'solid',
		customColor = '',
		...restProps
	}: ProgressProps = $props();
</script>

<progress
	data-color={color}
	data-variant={variant}
	style:--color-custom={color === 'custom' ? customColor : undefined}
	{...restProps}
></progress>
