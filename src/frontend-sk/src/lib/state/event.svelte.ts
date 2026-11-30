import { getContext, onDestroy, setContext } from 'svelte';
import { EventKey } from '$lib/api';

export class GlobalEventStreamWrapper {
	#eventSource: EventSource;

	constructor() {
		this.#eventSource = new EventSource('/api/events/listen');

		this.#eventSource.onerror = (err) => {
			console.error('Global EventBus stream connection lost or socket closed.', err);
		};

		try {
			onDestroy(() => {
				console.log('[EventBus Stream] Severing client connection line safely.');
				this.#eventSource.close();
			});
		} catch {
			// Ignore when constructed outside a component lifecycle
		}
	}

	on<T>(targetKey: EventKey, callback: (envelope: T) => void): () => void {
		const handler = (msgEvent: Event) => {
			try {
				const envelope: T = JSON.parse((msgEvent as MessageEvent).data);
				callback(envelope);
			} catch (err) {
				console.error(`Failed to parse incoming SSE frame for key [${targetKey}]:`, err);
			}
		};

		this.#eventSource.addEventListener(targetKey, handler);

		const unsubscribe = () => {
			this.#eventSource.removeEventListener(targetKey, handler);
		};

		try {
			onDestroy(unsubscribe);
		} catch {
			// Ignore when subscribed outside a component lifecycle
		}

		return unsubscribe;
	}

	close() {
		console.log('[EventBus Stream] Manually closing the streaming connection.');
		this.#eventSource.close();
	}
}

const EVENT_STREAM_KEY = Symbol('GLOBAL_EVENT_STREAM');

export function setEventStreamState(): GlobalEventStreamWrapper {
	return setContext(EVENT_STREAM_KEY, new GlobalEventStreamWrapper());
}

export function getEventStreamState(): GlobalEventStreamWrapper {
	return getContext(EVENT_STREAM_KEY) as GlobalEventStreamWrapper;
}
