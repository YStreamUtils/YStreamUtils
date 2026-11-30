<script lang="ts" module>
	export interface JsonSchemaProperty {
		$ref?: string;
		type?: string | string[];
		title?: string;
		default?: unknown;
		enum?: (string | number)[];
		format?: string;
		anyOf?: JsonSchemaProperty[];
		properties?: Record<string, JsonSchemaProperty>;
		required?: string[];
	}
</script>

<script lang="ts" generics="T extends object = object">
	import Self from './SchemaForm.svelte';

	let {
		schema,
		rootSchema = schema,
		data = $bindable({} as T)
	}: { schema: JsonSchemaProperty; rootSchema?: JsonSchemaProperty; data?: T } = $props();

	const model = $derived(data as Record<string, unknown>);

	function resolve(prop: JsonSchemaProperty): JsonSchemaProperty {
		if (prop?.$ref) {
			const path = prop.$ref.replace(/^#\//, '').split('/');
			const resolved = path.reduce<unknown>(
				(acc, key) =>
					acc && typeof acc === 'object' ? (acc as Record<string, unknown>)[key] : undefined,
				rootSchema
			);
			if (resolved && typeof resolved === 'object') {
				prop = resolved as JsonSchemaProperty;
			}
		}

		if (Array.isArray(prop?.anyOf)) {
			const nonNull = prop.anyOf.find((sub) => sub.type !== 'null');
			if (nonNull) return resolve({ ...prop, ...nonNull, anyOf: undefined });
		}

		return prop;
	}

	function getType(prop: JsonSchemaProperty) {
		return Array.isArray(prop?.type) ? prop.type.find((t) => t !== 'null') : prop?.type;
	}

	$effect(() => {
		for (const [key, rawProp] of Object.entries(schema?.properties ?? {})) {
			const prop = resolve(rawProp);
			const type = getType(prop);

			if (model[key] === undefined) {
				if (prop.default !== undefined) {
					model[key] = structuredClone(prop.default);
				} else if (type === 'object') {
					model[key] = {};
				}
			}
		}
	});
</script>

{#each Object.entries(schema?.properties ?? {}) as [key, rawProp] (key)}
	{@const prop = resolve(rawProp)}
	{@const type = getType(prop)}
	{@const label = prop.title ?? key}
	{@const required = schema.required?.includes(key)}

	<div data-field>
		<label for={key}>{label}{required ? ' *' : ''}</label>

		{#if prop.enum}
			<select id={key} bind:value={model[key]} {required}>
				{#each prop.enum as option (option)}
					<option value={option}>{option}</option>
				{/each}
			</select>
		{:else if type === 'boolean'}
			<input id={key} type="checkbox" bind:checked={model[key] as boolean} />
		{:else if type === 'number' || type === 'integer'}
			<input id={key} type="number" bind:value={model[key]} {required} />
		{:else if type === 'object'}
			<fieldset>
				<legend>{label}</legend>
				<Self schema={prop} {rootSchema} bind:data={model[key] as Record<string, unknown>} />
			</fieldset>
		{:else}
			<input
				id={key}
				type={prop.format === 'date' ? 'date' : prop.format === 'email' ? 'email' : 'text'}
				bind:value={model[key]}
				{required}
			/>
		{/if}
	</div>
{/each}
