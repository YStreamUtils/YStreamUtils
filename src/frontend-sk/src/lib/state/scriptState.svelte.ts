import { type UserScript } from '$lib/api';
import { getContext, onMount, setContext } from 'svelte';
export class ScriptState {
	scripts = $state<Record<string, UserScript>>({});

	constructor() {
		onMount(async () => {
			const loaded = await fetch('/api/scripts');
			const values: UserScript[] = await loaded.json();

			if (values.length === 0) {
				this.scripts = {
					default_script: await this.defaultScriptState('app:manual')
				};
				return;
			}

			const incomingScripts: Record<string, UserScript> = {};

			for (const value of values) {
				if (value == null) continue;

				incomingScripts[value.scriptId!] = {
					source: value.source!,
					eventKey: value.eventKey!,
					isEnabled: value.isEnabled,
				};
			}

			this.scripts = incomingScripts;
		});
	}

	async defaultScriptState(eventKey: string): Promise<UserScript> {
		const res = await fetch(`/api/lsp/default-text?eventKey=${encodeURIComponent(eventKey)}`);
		const defaultText: string = res.ok ? await res.json() : '';
		return {
			source: `${defaultText}\n`,
			eventKey: eventKey
		};
	}
}

const SCRIPT_KEY = Symbol('SCRIPT');

export function setScriptState(): ScriptState {
	return setContext(SCRIPT_KEY, new ScriptState());
}

export function getScriptState(): ScriptState {
	return getContext(SCRIPT_KEY);
}
