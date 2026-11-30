<script lang="ts">
	import type { UserProfile, Platform } from '$lib/api';

	interface Props {
		platform: Platform;
		profile: UserProfile;
	}

	let { platform, profile }: Props = $props();

</script>

<div data-connected-account>
	<img src={profile.avatarUrl} alt="Avatar" />
	<span>Connected</span>
</div>
