import type { DesignSystemColor } from '$lib/utils/variant';

export interface ToastItem {
	id: string;
	message: string;
	color: DesignSystemColor;
}

class ToastStore {
	items = $state<ToastItem[]>([]);

	show(message: string, color: DesignSystemColor = 'surface', duration = 4000) {
		const id = crypto.randomUUID();
		this.items.push({ id, message, color });

		if (duration > 0) {
			setTimeout(() => this.dismiss(id), duration);
		}

		return id;
	}

	dismiss(id: string) {
		this.items = this.items.filter((t) => t.id !== id);
	}
}

export const toast = new ToastStore();
