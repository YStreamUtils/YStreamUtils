<script lang="ts">
	import { onDestroy, onMount } from 'svelte';
	import { EditorView, basicSetup } from 'codemirror';
	import { oneDark } from '@codemirror/theme-one-dark';
	import {
		Compartment,
		EditorState,
		Prec,
		RangeSetBuilder,
		StateEffect,
		StateField
	} from '@codemirror/state';
	import {
		acceptCompletion,
		autocompletion,
		type CompletionContext
	} from '@codemirror/autocomplete';
	import { indentMore, indentLess } from '@codemirror/commands';
	import { Decoration, keymap, hoverTooltip, tooltips, type DecorationSet } from '@codemirror/view';
	import { linter, lintGutter, type Diagnostic, type Action } from '@codemirror/lint';
	import { StreamLanguage, highlightingFor } from '@codemirror/language';
	import { csharp } from '@codemirror/legacy-modes/mode/clike';
	import { highlightTree } from '@lezer/highlight';
	import { vscodeKeymap } from '@replit/codemirror-vscode-keymap';
	import { csharpLanguage } from '@replit/codemirror-lang-csharp';
    import type {LspCompletionItem, LspQuickAction, LspSemanticToken, ScriptDiagnosticsResponse} from "$lib/api";


	export interface LspProviders {
		getCompletions?: (
			code: string,
			position: number,
			signal: AbortSignal
		) => Promise<LspCompletionItem[] | null>;
		getHover?: (code: string, position: number) => Promise<string | null>;
		getDiagnostics?: (code: string) => Promise<ScriptDiagnosticsResponse | null>;
		getQuickActions?: (
			code: string,
			startOffset: number,
			endOffset: number
		) => Promise<LspQuickAction[] | null>;
		formatCode?: (code: string, position: number) => Promise<string | null>;
	}

	interface Props {
		userScript?: string;
		providers?: LspProviders;
	}

	let {
		userScript = $bindable('// Type "plugins." or "context." here!\n'),
		providers = {}
	}: Props = $props();

	let container: HTMLDivElement;
	let viewInstance = $state.raw<EditorView | null>(null);
	let isUpdatingFromState = false;
	let initialized = false;

	const languageProviderCompartment = new Compartment();

	const typeDeco = Decoration.mark({ class: 'cm-sem-type' });
	const methodDeco = Decoration.mark({ class: 'cm-sem-method' });
	const varDeco = Decoration.mark({ class: 'cm-sem-var' });
	const propDeco = Decoration.mark({ class: 'cm-sem-prop' });

	const setSemanticTokensEffect = StateEffect.define<LspSemanticToken[]>();

	function getDecorationForKind(kind: string) {
		switch (kind) {
			case 'class name':
			case 'record class name':
			case 'struct name':
			case 'record struct name':
			case 'interface name':
			case 'enum name':
			case 'delegate name':
			case 'type parameter name':
				return typeDeco;
			case 'method name':
			case 'extension method name':
				return methodDeco;
			case 'property name':
			case 'constant name':
			case 'enum member name':
				return propDeco;
			case 'field name':
			case 'local name':
			case 'parameter name':
			default:
				return varDeco;
		}
	}

	function mapCompletionType(rawType?: string): string {
		const t = rawType?.toLowerCase() ?? '';
		if (t.includes('method') || t.includes('function')) return 'method';
		if (t.includes('prop')) return 'property';
		if (t.includes('field') || t.includes('local') || t.includes('param') || t.includes('var'))
			return 'variable';
		if (t.includes('class') || t.includes('struct') || t.includes('record')) return 'class';
		if (t.includes('interface')) return 'interface';
		if (t.includes('enum')) return 'enum';
		if (t.includes('const')) return 'constant';
		if (t.includes('namespace') || t.includes('module')) return 'namespace';
		if (t.includes('keyword')) return 'keyword';
		return 'text';
	}

	const semanticTokensField = StateField.define<DecorationSet>({
		create() {
			return Decoration.none;
		},
		update(decorations, tr) {
			decorations = decorations.map(tr.changes);
			for (const effect of tr.effects) {
				if (effect.is(setSemanticTokensEffect)) {
					const builder = new RangeSetBuilder<Decoration>();
					const docLen = tr.state.doc.length;
					const sorted = [...effect.value].sort((a, b) => a.start - b.start);

					for (const token of sorted) {
						const from = Math.max(0, Math.min(token.start, docLen));
						const to = Math.max(from, Math.min(token.end, docLen));
						if (from < to) {
							builder.add(from, to, getDecorationForKind(token.kind));
						}
					}
					decorations = builder.finish();
				}
			}
			return decorations;
		},
		provide: (f) => EditorView.decorations.from(f)
	});

	function highlightCSharpFragment(code: string, state: EditorState): HTMLElement {
		const pre = document.createElement('pre');
		pre.className = 'cm-roslyn-hover-code';

		const tree = csharpLanguage.parser.parse(code);
		let pos = 0;

		highlightTree(tree, { style: (t) => highlightingFor(state, t) }, (from, to, classes) => {
			if (from > pos) {
				pre.appendChild(document.createTextNode(code.slice(pos, from)));
			}
			const span = document.createElement('span');
			span.className = classes;
			span.textContent = code.slice(from, to);
			pre.appendChild(span);
			pos = to;
		});

		if (pos < code.length) {
			pre.appendChild(document.createTextNode(code.slice(pos)));
		}

		return pre;
	}

	function renderHoverDom(hoverText: string, state: EditorState): HTMLElement {
		const wrapper = document.createElement('div');
		wrapper.className = 'cm-roslyn-hover';

		if (hoverText.includes('```')) {
			const parts = hoverText.split(/```(?:csharp|cs)?\r?\n([\s\S]*?)```/g);
			parts.forEach((part, index) => {
				const trimmed = part.trim();
				if (!trimmed) return;

				if (index % 2 === 1) {
					wrapper.appendChild(highlightCSharpFragment(trimmed, state));
				} else {
					const doc = document.createElement('div');
					doc.className = 'cm-roslyn-hover-doc';
					doc.textContent = trimmed;
					wrapper.appendChild(doc);
				}
			});
			return wrapper;
		}

		const [signature, ...rest] = hoverText.split(/\r?\n\r?\n|\r?\n/);
		if (signature) {
			wrapper.appendChild(highlightCSharpFragment(signature, state));
		}

		const docBody = rest.join('\n').trim();
		if (docBody) {
			const doc = document.createElement('div');
			doc.className = 'cm-roslyn-hover-doc';
			doc.textContent = docBody
				.replace(/<\/?(?:summary|remarks|returns|param|typeparam)[^>]*>/gi, '')
				.trim();
			wrapper.appendChild(doc);
		}

		return wrapper;
	}

	function mapSeverity(severity?: string): Diagnostic['severity'] {
		const s = severity?.toLowerCase() ?? 'error';
		if (s.includes('warn')) return 'warning';
		if (s.includes('info') || s.includes('hint')) return 'info';
		return 'error';
	}

	async function applyFormatDocument(
		view: EditorView,
		formatFn: NonNullable<LspProviders['formatCode']>
	) {
		const currentPos = view.state.selection.main.head;
		const formatted = await formatFn(view.state.doc.toString(), currentPos);

		if (!formatted || formatted === view.state.doc.toString()) return;

		view.dispatch({
			changes: { from: 0, to: view.state.doc.length, insert: formatted },
			selection: { anchor: Math.min(currentPos, formatted.length) }
		});
	}

	function createRoslynExtensions(activeProviders: LspProviders) {
		const extensions = [];

		if (activeProviders.getCompletions) {
			const getCompletions = activeProviders.getCompletions;
			const completionSource = async (ctx: CompletionContext) => {
				const word = ctx.matchBefore(/\w*/);
				const charBefore = ctx.pos > 0 ? ctx.state.sliceDoc(ctx.pos - 1, ctx.pos) : '';
				if ((!word || word.from === word.to) && charBefore !== '.' && !ctx.explicit) {
					return null;
				}

				const controller = new AbortController();
				ctx.addEventListener('abort', () => controller.abort());

				try {
					const items = await getCompletions(ctx.state.doc.toString(), ctx.pos, controller.signal);

					if (!items) return null;

					return {
						from: word ? word.from : ctx.pos,
						validFor: /^\w*$/,
						options: items.map((item) => ({
							label: item.label,
							type: mapCompletionType(item.type),
							detail: item.detail || undefined
						}))
					};
				} catch (err: unknown) {
					if (err instanceof Error && err.name === 'AbortError') return null;
					throw err;
				}
			};

			extensions.push(autocompletion({ override: [completionSource] }));
		}

		if (activeProviders.getHover) {
			const getHover = activeProviders.getHover;
			const hoverExtension = hoverTooltip(async (view, pos) => {
				const word = view.state.wordAt(pos);
				if (!word) return null;

				const hoverText = await getHover(view.state.doc.toString(), pos);
				if (!hoverText) return null;

				return {
					pos: word.from,
					end: word.to,
					create() {
						return { dom: renderHoverDom(hoverText, view.state) };
					}
				};
			});

			extensions.push(hoverExtension);
		}

		if (activeProviders.getDiagnostics) {
			const getDiagnostics = activeProviders.getDiagnostics;
			const getQuickActions = activeProviders.getQuickActions;

			const diagnosticsLinter = linter(
				async (view) => {
					const result = await getDiagnostics(view.state.doc.toString());
					if (!result) return [];

					const diagnostics = Array.isArray(result) ? result : (result.diagnostics ?? []);
					const tokens = Array.isArray(result) ? undefined : result.tokens;

					if (tokens) {
						queueMicrotask(() => {
							view.dispatch({
								effects: setSemanticTokensEffect.of(tokens)
							});
						});
					}

					const docLen = view.state.doc.length;

					return diagnostics.map((d): Diagnostic => {
						const from = Math.max(0, Math.min(d.from, docLen));
						const to = Math.max(from, Math.min(d.to, docLen));

                        const actions: Action[] = getQuickActions
                            ? [
                                {
                                    name: 'Quick Fix...',
                                    apply: async (targetView) => {
                                        const quickActions = await getQuickActions(
                                            targetView.state.doc.toString(),
                                            from,
                                            to
                                        );
                                        const fix = quickActions?.[0];
                                        if (!fix) return;

                                        const doc = targetView.state.doc;

                                        const startLineInfo = doc.line(Math.min(Math.max(1, fix.startLine), doc.lines));
                                        const endLineInfo = doc.line(Math.min(Math.max(1, fix.endLine), doc.lines));

                                        const changeFrom = Math.min(startLineInfo.from + (fix.startColumn - 1), startLineInfo.to);
                                        const changeTo = Math.min(endLineInfo.from + (fix.endColumn - 1), endLineInfo.to);

                                        targetView.dispatch({
                                            changes: {
                                                from: changeFrom,
                                                to: changeTo,
                                                insert: fix.newText
                                            }
                                        });
                                    }
                                }
                            ]
                            : [];


                        return {
							from,
							to,
							severity: mapSeverity(d.severity),
							message: d.message,
							source: d.code,
							actions
						};
					});
				},
				{ delay: 450 }
			);

			extensions.push(lintGutter(), diagnosticsLinter);
		}

		if (activeProviders.formatCode) {
			const formatFn = activeProviders.formatCode;
			const formatKeymap = Prec.high(
				keymap.of([
					{
						key: 'Shift-Alt-f',
						run: (view) => {
							void applyFormatDocument(view, formatFn);
							return true;
						}
					}
				])
			);

			extensions.push(formatKeymap);
		}

		return extensions;
	}

	onMount(() => {
		const tabInterceptor = Prec.highest(
			keymap.of([
				{
					key: 'Tab',
					run: (targetView) => acceptCompletion(targetView) || indentMore(targetView)
				},
				{
					key: 'Shift-Tab',
					run: (targetView) => indentLess(targetView)
				}
			])
		);

		viewInstance = new EditorView({
			parent: container,
			state: EditorState.create({
				doc: userScript,
				extensions: [
					tabInterceptor,
					basicSetup,
					keymap.of(vscodeKeymap),
					oneDark,
					tooltips({ parent: document.body }),
					StreamLanguage.define(csharp as unknown as Parameters<typeof StreamLanguage.define>[0]),
					semanticTokensField,
					languageProviderCompartment.of(createRoslynExtensions(providers)),
					EditorView.updateListener.of((u) => {
						if (u.docChanged && !isUpdatingFromState) {
							isUpdatingFromState = true;
							userScript = u.state.doc.toString();
							isUpdatingFromState = false;
						}
					})
				]
			})
		});

		initialized = true;
	});

	$effect(() => {
		const extensions = createRoslynExtensions(providers);
		if (viewInstance && initialized) {
			viewInstance.dispatch({
				effects: languageProviderCompartment.reconfigure(extensions)
			});
		}
	});

	$effect(() => {
		if (viewInstance && userScript !== viewInstance.state.doc.toString() && !isUpdatingFromState) {
			isUpdatingFromState = true;
			viewInstance.dispatch({
				changes: { from: 0, to: viewInstance.state.doc.length, insert: userScript }
			});
			isUpdatingFromState = false;
		}
	});

	onDestroy(() => viewInstance?.destroy());
</script>

<div data-editor bind:this={container}></div>
