<script lang="ts">
	import { Paintbrush } from '@lucide/svelte';
	import Button from '$lib/components/base/Button.svelte';

	interface Props {
		value?: string;
		class?: string;
	}

	let { value = $bindable('#9900ff'), class: className = '' }: Props = $props();

	const id = $props.id();

	const presets = [
		{ value: '#9900ff', label: 'Purple' },
		{ value: '#00ff99', label: 'Green' },
		{ value: '#ff9900', label: 'Orange' },
		{ value: '#ff0000', label: 'Red' },
		{ value: '#0000ff', label: 'Blue' },
		{ value: '#00ffff', label: 'Cyan' },
		{ value: '#ff00ff', label: 'Magenta' }
	];

	let nativePickerInput: HTMLInputElement;
	let popoverElement: HTMLDivElement;

	function closePopover() {
		popoverElement?.hidePopover();
	}
</script>

<div data-color-picker style="display: contents;">
	<Button
		class={className}
		style="anchor-name: --picker-anchor-{id};"
		title="Open color picker"
		color="surface"
		popovertarget={id}
	>
		<div data-swatch data-swatch-preview style:background-color={value}></div>
		<span>{value}</span>
	</Button>

	<div bind:this={popoverElement} {id} popover style="position-anchor: --picker-anchor-{id};">
		<div data-swatch-grid>
			{#each presets as preset (preset.value)}
				<button
					type="button"
					data-swatch
					data-active={value === preset.value || undefined}
					style:background-color={preset.value}
					title="Select {preset.label}"
					aria-label="Select {preset.label}"
					onclick={() => {
						value = preset.value;
						closePopover();
					}}
				></button>
			{/each}
		</div>

		<br />
		<Button
			type="button"
			align="center"
			color="transparent"
			icon={Paintbrush}
			iconSize={14}
			onclick={() => nativePickerInput.click()}
		>
			<span>Custom Color</span>
		</Button>

		<input
			bind:this={nativePickerInput}
			type="color"
			class="sr-only"
			bind:value
			aria-label="Custom color picker canvas"
			onchange={closePopover}
		/>
	</div>
</div>
