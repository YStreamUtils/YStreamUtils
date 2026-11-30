import {
	type Platform as PlatformType,
	type UserProfile,
	Platform, saveOAuthConfig, checkOAuthConfig, getPlatformProfile, connectPlatformAuth
} from '$lib/api';

export const profiles = $state<Partial<Record<PlatformType, UserProfile>>>({});

export const isLoadingProfile = $state<Partial<Record<PlatformType, boolean>>>({});
export const isLoggingIn = $state<Partial<Record<PlatformType, boolean>>>({});

export async function fetchProfile(platform: Platform) {
	isLoadingProfile[platform] = true;
	try {
		const profile = await getPlatformProfile({
			platform: platform,
			isBot: false
		});
		if (profile.status === 200) {
			profiles[platform] = profile.data;
		}
	} catch (err) {
		console.error('Failed to recover profile:', err);
	} finally {
		isLoadingProfile[platform] = false;
	}
}

export async function handleConnect(platform: Platform) {
	isLoggingIn[platform] = true;
	try {
		const response = await connectPlatformAuth({
			bot: false,
			platform
		});
		if (response.status === 200) {
			await fetchProfile(platform);
		}
	} catch (err) {
		console.error('Authentication failed:', err);
	} finally {
		isLoggingIn[platform] = false;
	}
}

export async function saveConfig(platform: Platform, clientId: string, clientSecret: string) {
	try {
		await saveOAuthConfig({
			platform: platform,
			clientId: clientId,
			clientSecret: clientSecret
		});
	} catch (err) {
		console.error('Failed to save auth config:', err);
	}
}

export async function loadAllProfiles() {
	for (const platform of Object.keys(platforms)) {
		if (await hasConfig(platform as Platform)) await fetchProfile(platform as Platform);
	}
}

export async function hasConfig(platform: Platform): Promise<boolean> {
	const res = await checkOAuthConfig({
		platform: platform
	});
	return res.status === 200;
}

export const platforms: Partial<Record<PlatformType, string>> = {
	[Platform.YouTube]: 'YouTube',
	[Platform.Twitch]: 'Twitch'
	//[Platform.PlatformKick]: "Kick",
};
