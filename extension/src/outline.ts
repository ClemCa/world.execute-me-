import * as vscode from 'vscode';

//! outline and folding come from the same walk. the grammar is indentation
//! scoped, so a block is a header line plus every following line that is
//! indented further. blank lines and comment-only lines never close a block;
//! the next line of code does.

interface Header {
	line: number;
	indent: number;
	column: number;
	label: string;
	detail: string;
	kind: vscode.SymbolKind;
	block: boolean;
}

interface Node {
	header: Header;
	children: Node[];
	endLine: number;
}

export function registerOutline(context: vscode.ExtensionContext): void {
	context.subscriptions.push(
		vscode.languages.registerDocumentSymbolProvider({ language: 'world' }, {
			provideDocumentSymbols(document) {
				return buildTree(document).map(node => toSymbol(document, node));
			},
		}),
		vscode.languages.registerFoldingRangeProvider({ language: 'world' }, {
			provideFoldingRanges(document) {
				const ranges: vscode.FoldingRange[] = [];
				collectRanges(buildTree(document), ranges);
				return ranges;
			},
		}),
	);
}

/** Nest every header by its indentation column. Non-headers still close blocks. */
function buildTree(document: vscode.TextDocument): Node[] {
	const roots: Node[] = [];
	const stack: Node[] = [];

	for (let line = 0; line < document.lineCount; line++) {
		const text = document.lineAt(line).text;
		const code = stripComment(text).trim();
		if (code.length === 0) {
			continue;
		}

		const indent = indentation(text);
		while (stack.length > 0 && stack[stack.length - 1].header.indent >= indent) {
			stack.pop()!.endLine = line - 1;
		}

		const header = headerOf(text, line, indent);
		if (header === undefined) {
			continue;
		}

		const node: Node = { header, children: [], endLine: line };
		if (stack.length > 0) {
			stack[stack.length - 1].children.push(node);
		} else {
			roots.push(node);
		}
		if (header.block) {
			stack.push(node);
		}
	}

	while (stack.length > 0) {
		stack.pop()!.endLine = document.lineCount - 1;
	}
	return roots;
}

/** Only block headers and cell declarations get outline symbols. */
function headerOf(text: string, line: number, indent: number): Header | undefined {
	const code = stripComment(text).trimEnd();
	const tail = code.replace(/;$/, '');
	const start = tail.lastIndexOf(';') + 1;
	const statement = tail.slice(start).trim();
	const column = start + indentation(tail.slice(start));
	const block = /^(world|entity|theorem|rule|action|when|suppose|repeat|recover)\b.*:$/.exec(statement);
	if (block !== null) {
		const kind = block[1] === 'world' ? vscode.SymbolKind.Module
			: block[1] === 'entity' ? vscode.SymbolKind.Object
			: ['action', 'rule', 'theorem'].includes(block[1])
			? vscode.SymbolKind.Function
			: vscode.SymbolKind.Event;
		return { line, indent, column, label: statement.slice(0, -1), block: true, detail: block[1], kind };
	}
	if (/^relation\b/.test(statement)) {
		return {line, indent, column, label: statement, block: false, detail: 'relation', kind: vscode.SymbolKind.Interface};
	}

	const declaration = /^(slot|input)\s+([A-Za-z_][A-Za-z0-9_.]*)\s*:\s*(.+)$/.exec(statement);
	if (declaration !== null) {
		return {
			line,
			indent,
			column,
			label: statement,
			detail: declaration[1],
			kind: declaration[1] === 'input' ? vscode.SymbolKind.Constant : vscode.SymbolKind.Variable,
			block: false,
		};
	}
	return undefined;
}

function toSymbol(document: vscode.TextDocument, node: Node): vscode.DocumentSymbol {
	const endLine = Math.max(node.header.line, Math.min(node.endLine, document.lineCount - 1));
	const symbol = new vscode.DocumentSymbol(
		node.header.label,
		node.header.detail,
		node.header.kind,
		new vscode.Range(node.header.line, 0, endLine, document.lineAt(endLine).text.length),
		new vscode.Range(
			node.header.line,
			node.header.column,
			node.header.line,
			node.header.column + node.header.label.length,
		),
	);
	symbol.children = node.children.map(child => toSymbol(document, child));
	return symbol;
}

function collectRanges(nodes: Node[], ranges: vscode.FoldingRange[]): void {
	for (const node of nodes) {
		if (node.header.block && node.endLine > node.header.line) {
			ranges.push(new vscode.FoldingRange(node.header.line, node.endLine));
		}
		collectRanges(node.children, ranges);
	}
}

/** `//` is the only comment form, so the first occurrence starts the comment. */
function stripComment(text: string): string {
	const comment = text.indexOf('//');
	return comment < 0 ? text : text.slice(0, comment);
}

/** Tabs count as one column here; the language only compares nesting, not width. */
function indentation(text: string): number {
	let count = 0;
	while (count < text.length && (text[count] === ' ' || text[count] === '\t')) {
		count++;
	}
	return count;
}
