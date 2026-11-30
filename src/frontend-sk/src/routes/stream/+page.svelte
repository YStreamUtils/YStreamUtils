<script lang="ts">
	import Button from '$lib/components/base/Button.svelte';
	import Card from '$lib/components/base/Card.svelte';
	import Badge from '$lib/components/base/Badge.svelte';
	import { getStreamState } from '$lib/state/streamState.svelte';

	let streamState = getStreamState();
</script>

<div class="stream-grid">
	<Card style="display: flex; flex-direction: column; height: 100%; overflow: hidden;">
		<div class="chat-header">Chat</div>

		<div class="chat-viewport">
			{#each streamState.messages as msg, index (index)}
				<div class="chat-row">
					<span class="chat-author" style:color={msg.data.user?.authorColor}>
						{msg.data.user?.author}:
					</span>
					<span>{msg.data.message}</span>
				</div>
			{/each}
		</div>
	</Card>

	<div class="player-column">
		<div class="player-actions">
			<Button onclick={streamState.initialize}>Refresh Streams</Button>
			<Button onclick={streamState.getAllMetrics}>Refresh Metrics</Button>
		</div>

		{#each Object.entries(streamState.activeStreamVideoIds) as [videoId] (videoId)}
			<Card style="overflow: hidden;">
				<iframe
					title="Youtube Stream - {videoId}"
					src="https://youtube.com/embed/{videoId}?autoplay=1&mute=1&controls=0&modestbranding=1&rel=0"
					width="100%"
					allow="autoplay; encrypted-media; picture-in-picture"
					referrerpolicy="strict-origin-when-cross-origin"
					allowfullscreen
					class="player-frame"
				></iframe>

				<div class="player-footer">
					<span>Live Stream ID: {videoId}</span>
					<Badge>{streamState.concurrentViewersMap.get(videoId) ?? 0} viewers</Badge>
				</div>
			</Card>
		{/each}
	</div>
</div>

<style>
	.stream-grid {
		display: grid;
		grid-template-columns: [sidebar] 600px [content] minmax(0, 1fr);
		gap: var(--space-2);
		width: 100%;
		height: 100%;
	}

	.chat-header {
		padding: var(--space-3);
		font-weight: bold;
		border-bottom: 1px solid light-dark(var(--neutral-200), var(--neutral-800));
	}

	.chat-viewport {
		display: flex;
		flex: 1;
		flex-direction: column;
		gap: var(--space-2);
		padding: var(--space-3);
		overflow-y: auto;
	}

	.chat-row {
		font-size: 0.8125rem;
		line-height: 1.4;
	}

	.chat-author {
		margin-right: var(--space-1);
		font-weight: bold;
	}

	.player-column {
		display: flex;
		flex-direction: column;
		gap: var(--space-4);
		height: 100%;
		padding: var(--space-2);
		overflow-y: auto;
	}

	.player-actions {
		display: flex;
		flex-wrap: wrap;
		gap: var(--space-2);
	}

	.player-frame {
		display: block;
		aspect-ratio: 16 / 9;
		border: none;
	}

	.player-footer {
		display: flex;
		flex-wrap: wrap;
		align-items: center;
		justify-content: space-between;
		padding: var(--space-2) var(--space-3);
		font-size: 0.75rem;
		color: var(--color-text-muted);
	}
</style>
