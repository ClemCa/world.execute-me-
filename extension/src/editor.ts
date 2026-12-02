import * as vscode from 'vscode';
import { help, SourceIndex, SymbolInfo, Token } from './symbols';

const selector = { language: 'world' };
const numericDomain = /^(?:int|float)$/;
const cache = new WeakMap<vscode.TextDocument, {version: number; index: SourceIndex}>();

function indexFor(document: vscode.TextDocument) {
	let entry = cache.get(document);
	if (entry?.version !== document.version) {
		entry = {version: document.version, index: new SourceIndex(document.getText())};
		cache.set(document, entry);
	}
	return entry.index;
}

function codeBefore(document: vscode.TextDocument, position: vscode.Position) {
	return document.lineAt(position).text.slice(0, position.character);
}

function target(document: vscode.TextDocument, position: vscode.Position) {
	if (codeBefore(document, position).includes('//')) return;
	const range = document.getWordRangeAtPosition(position, /[A-Za-z_]\w*/g);
	if (!range) return;
	const symbol = indexFor(document).bindings.get(document.offsetAt(range.start));
	return {range, symbol, word: document.getText(range)};
}

function span(document: vscode.TextDocument, token: Token) {
	return new vscode.Range(document.positionAt(token.start), document.positionAt(token.end));
}

function description(symbol: SymbolInfo) {
	const markdown = new vscode.MarkdownString();
	markdown.appendCodeblock(symbol.label, 'world');
	markdown.appendText(help[symbol.kind] ?? symbol.kind);
	return markdown;
}

function renameTarget(doc: vscode.TextDocument, pos: vscode.Position) {
	const symbol = target(doc, pos)?.symbol;
	// Dotted paths, implicit event names and shadowable values need different
	// refactorings. Only offer rename for explicit, unambiguous named definitions.
	if (!symbol || !['action', 'rule', 'relation', 'theorem'].includes(symbol.kind))
		throw new Error('Rename is available on named actions, rules, relations and theorems.');
	return symbol;
}

export function registerEditor(context: vscode.ExtensionContext) {
	const languages = vscode.languages;
	context.subscriptions.push(
		languages.registerHoverProvider(selector, {
			provideHover(doc, pos) {
				const hit = target(doc, pos);
				if (hit?.symbol) return new vscode.Hover(description(hit.symbol), hit.range);
				if (hit && Object.hasOwn(help, hit.word)) return new vscode.Hover(help[hit.word], hit.range);
			},
		}),
		languages.registerDefinitionProvider(selector, {
			provideDefinition(doc, pos) {
				const symbol = target(doc, pos)?.symbol;
				if (symbol) return new vscode.Location(doc.uri, span(doc, symbol.token));
			},
		}),
		languages.registerReferenceProvider(selector, {
			provideReferences(doc, pos, options) {
				const symbol = target(doc, pos)?.symbol;
				return symbol?.uses
					.filter(t => options.includeDeclaration || t.start !== symbol.token.start)
					.map(t => new vscode.Location(doc.uri, span(doc, t)));
			},
		}),
		languages.registerDocumentHighlightProvider(selector, {
			provideDocumentHighlights(doc, pos) {
				return target(doc, pos)?.symbol?.uses.map(t => new vscode.DocumentHighlight(span(doc, t)));
			},
		}),
		languages.registerRenameProvider(selector, {
			prepareRename(doc, pos) {
				renameTarget(doc, pos);
				return target(doc, pos)!.range;
			},
			provideRenameEdits(doc, pos, name) {
				const symbol = renameTarget(doc, pos);
				if (!/^[A-Za-z_]\w*$/.test(name) || Object.hasOwn(help, name))
					throw new Error('Choose a World identifier other than a language keyword.');
				if (indexFor(doc).symbols.some(s => s !== symbol && s.name === name))
					throw new Error(`A declaration named ${name} already exists.`);
				const edit = new vscode.WorkspaceEdit();
				for (const use of symbol.uses) edit.replace(doc.uri, span(doc, use), name);
				return edit;
			},
		}),
		languages.registerCompletionItemProvider(selector, {
			provideCompletionItems(doc, pos) {
				const before = codeBefore(doc, pos);
				if (before.includes('//')) return [];
				const statement = before.slice(before.lastIndexOf(';') + 1);
				const initializer = /^\s*slot\s+[\w.]+\s*:\s*([^=]+)=\s*\w*$/.exec(statement);
				if (initializer) {
					const domain = initializer[1].trim();
					const values = new Set(numericDomain.test(domain) ? [] : domain.split('|').map(v => v.trim()));
					values.add('unknown');
					return [...values].map(v => new vscode.CompletionItem(v, vscode.CompletionItemKind.EnumMember));
				}
				const value = /(?:^|\s|\()([\w.]+)\s+(is(?:\s+not)?|from(?:\s+\S+\s+to)?)\s+[\w.+-]*$/.exec(statement);
				if (value) {
					const index = indexFor(doc);
					const cell = index.lookup('slot', value[1]) ?? index.lookup('input', value[1]);
					if (cell) {
						const [domain, initial] = cell.label.split(':')[1]?.split('=') ?? [];
						const values = new Set(numericDomain.test(domain?.trim() ?? '') ? [] : domain?.split('|').map(v => v.trim()));
						const condition = /^\s*(?:assert\s*\(|claim\s*\(|when\b|requires\b|raise\b.*\bwhen\b)/.test(statement);
						const scalar = /^[\w.+-]+(?:\s*\|\s*[\w.+-]+)*$/.test(domain?.trim() ?? '');
						if ((condition && scalar && value[2].startsWith('is'))
							|| (value[2] === 'from' && initial?.trim() === 'unknown')) values.add('unknown');
						return [...values].map(v => new vscode.CompletionItem(v, vscode.CompletionItemKind.EnumMember));
					}
				}
				const prefix = /(?:[A-Za-z_]\w*\.)+[A-Za-z_0-9]*$/.exec(before);
				const items = indexFor(doc).visible(doc.offsetAt(pos))
					.filter(s => !prefix || s.name.startsWith(prefix[0]))
					.map(s => {
						const callable = s.kind === 'relation' || s.kind === 'action';
						const item = new vscode.CompletionItem(s.name, callable ? vscode.CompletionItemKind.Function : vscode.CompletionItemKind.Variable);
						item.detail = s.label;
						item.documentation = description(s);
						if (prefix) item.range = new vscode.Range(pos.line, prefix.index, pos.line, pos.character);
						if (callable && !doc.lineAt(pos).text.slice(pos.character).match(/^\w*\s*\(/)) {
							const snippet = new vscode.SnippetString().appendText(s.name + '(');
							s.parameters.forEach((p, i) => {
								if (i) snippet.appendText(', ');
								snippet.appendPlaceholder(p);
							});
							item.insertText = snippet.appendText(')');
						}
						return item;
					});
				if (!prefix) for (const [keyword, docstring] of Object.entries(help)) {
					const item = new vscode.CompletionItem(keyword, vscode.CompletionItemKind.Keyword);
					item.documentation = docstring;
					items.push(item);
				}
				return items;
			},
		}, '.'),
		languages.registerSignatureHelpProvider(selector, {
			provideSignatureHelp(doc, pos) {
				const before = codeBefore(doc, pos);
				if (before.includes('//')) return;
				const call = /([A-Za-z_]\w*)\s*\(([^();]*)$/.exec(before);
				if (!call) return;
				const symbol = target(doc, new vscode.Position(pos.line, call.index))?.symbol;
				if (!symbol || !['relation', 'action'].includes(symbol.kind)) return;
				const signature = new vscode.SignatureInformation(`${symbol.name}(${symbol.parameters.join(', ')})`, help[symbol.kind]);
				signature.parameters = symbol.parameters.map(p => new vscode.ParameterInformation(p));
				const result = new vscode.SignatureHelp();
				result.signatures = [signature];
				result.activeSignature = 0;
				result.activeParameter = Math.min(call[2].split(',').length - 1, Math.max(0, signature.parameters.length - 1));
				return result;
			},
		}, '(', ','),
	);
}
