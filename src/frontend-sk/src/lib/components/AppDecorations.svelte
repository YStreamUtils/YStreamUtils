<script lang="ts">
	import { Menu } from '@lucide/svelte';

	const { onMenuClicked } = $props<{ onMenuClicked: () => void }>();

	function sendWindowAction(actionName: string): void {
		(window.external as unknown as { sendMessage: (msg: string) => void }).sendMessage(actionName);
	}

	function handleMouseDown(e: MouseEvent) {
		const target = e.target as HTMLElement;
		if (target.closest('button') || target.closest('input') || target.closest('a')) {
			return;
		}

		sendWindowAction(JSON.stringify('cmd:drag'));
	}
</script>

<!-- svelte-ignore a11y_no_noninteractive_element_interactions -->
<header onmousedown={handleMouseDown} role="application" aria-label="Window drag region">
	<button
		data-color="transparent"
		style="justify-content: center; width: var(--space-8); height: var(--space-8); padding: 0;"
		onclick={() => onMenuClicked()}
	>
		<Menu size={24} />
	</button>
	<p>YStream<span>Utils</span></p>
</header>
