<script lang="ts">
	import {Platform, type UserProfile} from '$lib/api';
	import { getSettingsState } from '$lib/state/settings.svelte';
	import Card from '$lib/components/base/Card.svelte';
	import Expander from '$lib/components/base/Expander.svelte';
	import Dialog from '$lib/components/base/Dialog.svelte';
	import Switch from '$lib/components/base/Switch.svelte';
	import {ArrowLeftRight, Link2, Palette, Plus, User} from '@lucide/svelte';
	import SettingsRow from '$lib/components/SettingsRow.svelte';
	import ConnectedAccount from '$lib/components/ConnectedAccount.svelte';
	import Button from '$lib/components/base/Button.svelte';
	import Input from '$lib/components/base/Input.svelte';
	import ThemeDropdown from '$lib/components/ThemeDropdown.svelte';
	import ColorPicker from '$lib/components/ColorPicker.svelte';
	import * as auth from '$lib/state/auth.svelte';
	import { toast } from '$lib/state/toast.svelte';
	import {handleConnect, isLoadingProfile, isLoggingIn, profiles} from "$lib/state/auth.svelte";

	const settingsState = getSettingsState();

	let oauthDialogOpen = $state(false);
	let editingPlatform = $state<Platform | null>(null);

	function openOAuthDialog(platformKey: Platform) {
		editingPlatform = platformKey;
		oauthDialogOpen = true;
	}

	async function handleFormSubmit(
		e: SubmitEvent & { currentTarget: HTMLFormElement }
	): Promise<void> {
		e.preventDefault();
		if (!editingPlatform) return;

		const formData = new FormData(e.currentTarget);
		const clientId = String(formData.get('clientId') ?? '').trim();
		const clientSecret = String(formData.get('clientSecret') ?? '').trim();

		await auth.saveConfig(editingPlatform, clientId, clientSecret);
		oauthDialogOpen = false;
		toast.show(`${editingPlatform} OAuth2 config saved!`, 'success');
	}

	const platformColorMap: Record<Platform, string> = {
		[Platform.None]: '#000000',
		[Platform.YouTube]: '#FF0000',
		[Platform.Twitch]: '#9146FF'
	};
</script>

{#if settingsState.settings}
	<div class="settings-page">
		<main class="settings-container">
			<h1>Settings</h1>

			<div class="settings-stack">
				<Card>
					<Expander label="Linked Accounts" icon={User}>
						{#each Object.entries(auth.platforms) as [platform, display] (platform)}
							{@const platformKey = platform as Platform}

							<Card color="custom" customColor={platformColorMap[platformKey] || ''}>
								<Expander label={platform} icon={User}>
									<div class="settings-stack">
										<SettingsRow title={display || 'Null?'}>
											{#if isLoadingProfile[platformKey]}
												<p>Checking authentication metrics...</p>
											{:else if profiles[platformKey]}
												<ConnectedAccount
														platform={platformKey}
														profile={auth.profiles[platformKey] as UserProfile}
												/>
											{:else}
												<Button onclick={() => handleConnect(platformKey)} disabled={isLoggingIn[platformKey]} icon={Link2}>
													{isLoggingIn[platformKey] ? 'Connecting Browser...' : 'Link Account'}
												</Button>
											{/if}
										</SettingsRow>
										<SettingsRow title="OAuth2 Config">
											{#await auth.hasConfig(platformKey)}
												<Button color="surface" disabled>Checking config...</Button>
											{:then hasConfig}
												{#if hasConfig}
													<Button
														color="error"
														onclick={() => openOAuthDialog(platformKey)}
														icon={ArrowLeftRight}
													>
														Change Client and Secret
													</Button>
												{:else}
													<Button
														color="success"
														onclick={() => openOAuthDialog(platformKey)}
														icon={Plus}
													>
														Set Client and Secret
													</Button>
												{/if}
											{:catch error}
												<p>Error loading configuration: {error.message}</p>
											{/await}
										</SettingsRow>
									</div>
								</Expander>
							</Card>
						{/each}
					</Expander>
				</Card>

				{#if settingsState.settings.ui}
					<Card>
						<Expander label="Appearance" icon={Palette}>
							<SettingsRow
								title="Theme"
								description="Changes the theme between dark, light, and system."
							>
								<ThemeDropdown bind:value={settingsState.settings.ui.theme} />
							</SettingsRow>
							<hr class="settings-divider" />
							<SettingsRow title="Accent Color" description="Sets the main accent color.">
								<ColorPicker bind:value={settingsState.settings.ui.color} />
							</SettingsRow>
							<hr class="settings-divider" />
							<SettingsRow
								title="Fully Close Sidebar?"
								description="Toggles whether the sidebar should fully close."
							>
								<Switch bind:checked={settingsState.settings.ui.fullyCloseSidebar} />
							</SettingsRow>
						</Expander>
					</Card>
				{/if}
			</div>
		</main>
	</div>

	<Dialog
		bind:open={oauthDialogOpen}
		title={`${editingPlatform ?? ''} OAuth2 Config`}
		width="30rem"
	>
		<form id="oauth-config-form" onsubmit={handleFormSubmit}>
			<SettingsRow title="Client ID">
				<Input name="clientId" type="text" placeholder="Client ID" align="left" />
			</SettingsRow>
			<SettingsRow title="Client Secret">
				<Input name="clientSecret" type="password" placeholder="Client Secret" align="left" />
			</SettingsRow>
		</form>

		{#snippet footer()}
			<Button color="error" type="button" onclick={() => (oauthDialogOpen = false)}>Cancel</Button>
			<Button color="success" type="submit" form="oauth-config-form">Save</Button>
		{/snippet}
	</Dialog>
{/if}

<style>
	.settings-page {
		display: flex;
		flex-wrap: wrap;
		justify-content: center;
		width: 100%;
		height: 100%;
		padding: 2rem 1rem;
	}

	.settings-container {
		display: flex;
		flex-direction: column;
		gap: 2rem;
		width: 100%;
		max-width: 44rem;
	}

	.settings-container h1 {
		font-size: 1.75rem;
		font-weight: 600;
	}

	.settings-stack {
		display: flex;
		flex-direction: column;
		gap: var(--space-4);
	}

	.settings-divider {
		width: 100%;
		height: 1px;
		margin: var(--space-1) var(--space-0);
		background-color: light-dark(var(--neutral-200), var(--neutral-800-tint));
		border: none;
	}
</style>
