<script lang="ts">
	import type { ButtonProps } from '$lib/utils/variant';
	import type { Snippet, Component } from 'svelte';

	interface Props extends ButtonProps {
		icon?: Component<{ size?: number }> | null;
		iconSize?: number;
		children?: Snippet;
		active?: boolean;
	}

	let {
		color = 'surface',
		customColor = '',
		align = 'center',
		fullWidth = false,
		icon: Icon = null,
		iconSize = 16,
		children,
		class: className = '',
		active = false,
		...restProps
	}: Props = $props();
</script>

<button
	class={className || undefined}
	data-color={color}
	data-align={align}
	data-fullwidth={fullWidth || undefined}
	aria-pressed={active ? 'true' : 'false'}
	{...restProps}
	style:--color-custom={color === 'custom' ? customColor : undefined}
>
	{#if Icon}
		<span>
			<Icon size={iconSize} />
		</span>
	{/if}

	{#if children}
		<div>
			{@render children()}
		</div>
	{/if}
</button>
