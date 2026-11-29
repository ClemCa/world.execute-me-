// VS Code extension-host tests. Run with --extensionDevelopmentPath=extension
// and --extensionTestsPath=extension/tests/editor.cjs (use absolute paths).
const assert = require('node:assert/strict');
const vscode = require('vscode');

exports.run = async function () {
	const source = [
		'world graph:',
		'    relation edge(start, end)',
		'    theorem outgoing(x):',
		'        given edge(x, x)',
		'        prove some w where edge(x, w)',
		'    theorem unrelated(x):',
		'        given edge(x, x)',
		'        prove exists(x)',
		'    given edge(a, b)',
		'claim(edge(a, b)) // edge',
	].join('\r\n');
	const doc = await vscode.workspace.openTextDocument({language: 'world', content: source});
	await vscode.window.showTextDocument(doc);
	await vscode.extensions.getExtension('clemca.world-execute-me').activate();
	const position = (line, word, last = false) => {
		const text = doc.lineAt(line).text;
		return new vscode.Position(line, last ? text.lastIndexOf(word) : text.indexOf(word));
	};
	const query = (name, pos, ...args) =>
		vscode.commands.executeCommand(`vscode.execute${name}Provider`, doc.uri, pos, ...args);
	const edge = position(9, 'edge');
	const definitions = await query('Definition', edge);
	assert.equal(definitions[0].range.start.line, 1);
	assert.equal((await query('Definition', position(9, 'edge', true))).length, 0);
	assert.equal((await query('Definition', position(4, 'w)', true)))[0].range.start.character, position(4, 'w where').character);
	const refs = await query('Reference', position(3, 'x'));
	assert.deepEqual(refs.map(r => r.range.start.line).sort(), [2, 3, 3, 4]);
	assert.ok((await query('Hover', edge)).length);
	assert.ok((await query('DocumentHighlights', edge)).length >= 6);
	const edits = await vscode.commands.executeCommand('vscode.executeDocumentRenameProvider', doc.uri, edge, 'link');
	assert.equal(edits.get(doc.uri).length, 6);
	const signatures = await query('SignatureHelp', position(9, 'b)'));
	assert.equal(signatures.signatures[0].label, 'edge(start, end)');
	assert.equal(signatures.activeParameter, 1);
	const completions = await vscode.commands.executeCommand('vscode.executeCompletionItemProvider', doc.uri, position(4, 'edge'));
	assert.ok(completions.items.some(item => item.label === 'edge'));
	const outline = await vscode.commands.executeCommand('vscode.executeDocumentSymbolProvider', doc.uri);
	assert.ok(outline[0].children.some(symbol => symbol.name.includes('outgoing')));
};
