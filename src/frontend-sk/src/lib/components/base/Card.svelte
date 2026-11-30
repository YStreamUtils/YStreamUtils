<script lang="ts">
	import type { Snippet } from 'svelte';
	import type { VariantProps } from '$lib/utils/variant';

	interface Props extends VariantProps<'article'> {
		children?: Snippet;
	}

	let {
		color = 'surface',
		variant = 'solid',
		customColor = '',
		class: className = '',
		children,
		...props
	}: Props = $props();
</script>

<article
	data-color={color}
	data-variant={variant}
	class={className || undefined}
	{...props}
	style:--color-custom={customColor ?? undefined}
>
	{@render children?.()}
</article>
