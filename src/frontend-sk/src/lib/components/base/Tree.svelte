<script lang="ts" module>
	import type { Snippet } from 'svelte';

	export interface TreeNode {
		id: string;
		label: string;
		icon?: Snippet;
		children?: TreeNode[];
	}
</script>

<script lang="ts">
	import { Accordion } from 'bits-ui';
	import Button from './Button.svelte';
	import Tree from './Tree.svelte';

	interface Props {
		items: TreeNode[];
		activeId?: string;
		onSelect?: (node: TreeNode) => void;
	}

	let { items, activeId = '', onSelect }: Props = $props();
</script>

<Accordion.Root type="multiple" data-tree>
	{#each items as node (node.id)}
		{#if node.children && node.children.length > 0}
			<Accordion.Item value={node.id} data-tree-branch>
				<Accordion.Header>
					<Accordion.Trigger>
						{#snippet child({ props })}
							<Button {...props} color="transparent" align="left" fullWidth>
								<div data-tree-row>
									<span data-tree-chevron aria-hidden="true">▶</span>
									{#if node.icon}
										<span data-tree-icon>{@render node.icon()}</span>
									{/if}
									<span data-tree-label>{node.label}</span>
									<span data-tree-badge>{node.children?.length}</span>
								</div>
							</Button>
						{/snippet}
					</Accordion.Trigger>
				</Accordion.Header>

				<Accordion.Content>
					<div data-tree-group>
						<Tree items={node.children} {activeId} {onSelect} />
					</div>
				</Accordion.Content>
			</Accordion.Item>
		{:else}
			<div data-tree>
				<Button
					color="transparent"
					align="left"
					fullWidth
					active={activeId === node.id}
					onclick={() => onSelect?.(node)}
				>
					<div data-tree-row>
						{#if node.icon}
							<span data-tree-icon>{@render node.icon()}</span>
						{/if}
						<span data-tree-label>{node.label}</span>
					</div>
				</Button>
			</div>
		{/if}
	{/each}
</Accordion.Root>
