import { getContext, setContext } from 'svelte';
import { beforeNavigate, goto } from '$app/navigation';
import type { DesignSystemColor } from '$lib/utils/variant';

export interface ConfirmOptions {
	title?: string;
	message: string;
	confirmText?: string;
	cancelText?: string;
	color?: DesignSystemColor;
}

interface ActiveModal extends ConfirmOptions {
	resolve: (confirmed: boolean) => void;
}

const MODAL_KEY = Symbol('modal');

export class ModalState {
	current = $state<ActiveModal | null>(null);
	open = $state(false);

	confirm(options: ConfirmOptions): Promise<boolean> {
		if (this.current) {
			this.current.resolve(false);
		}

		return new Promise((resolve) => {
			this.current = {
				title: 'Confirm',
				confirmText: 'Confirm',
				cancelText: 'Cancel',
				color: 'accent',
				...options,
				resolve
			};
			this.open = true;
		});
	}

	close(confirmed = false) {
		this.open = false;
		const active = this.current;
		this.current = null;
		active?.resolve(confirmed);
	}
}

export function setModalState() {
	return setContext(MODAL_KEY, new ModalState());
}

export function getModalState() {
	return getContext<ModalState>(MODAL_KEY);
}

/**
 * Prompts with a confirmation modal before SvelteKit navigation when `isDirty()` is true.
 */
export function useUnsavedGuard(isDirty: () => boolean) {
	const modal = getModalState();
	let allowLeave = false;

	beforeNavigate(({ cancel, to }) => {
		if (allowLeave || !isDirty() || !to) return;

		cancel();
		modal
			.confirm({
				title: 'Unsaved Changes',
				message: 'You have unsaved changes. Leave without saving?',
				confirmText: 'Leave',
				cancelText: 'Stay',
				color: 'error'
			})
			.then((confirmed) => {
				if (confirmed) {
					allowLeave = true;
					// eslint-disable-next-line svelte/no-navigation-without-resolve
					goto(to.url);
				}
			});
	});
}
