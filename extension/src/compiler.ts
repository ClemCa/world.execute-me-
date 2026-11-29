import * as vscode from 'vscode';
import { execFile, execFileSync } from 'node:child_process';
import { existsSync } from 'node:fs';
import * as path from 'node:path';

//! the compiler lives next door, in the same repository. these commands are a
//! thin shell around `wec check` and `wec run`: the file is saved first, the
//! output is copied to a channel, and `path:line:column:` lines become editor
//! diagnostics.

interface ExecResult {
	code: number;
	stdout: string;
	stderr: string;
}

const output = vscode.window.createOutputChannel('world.execute(me)');
const diagnostics = vscode.languages.createDiagnosticCollection('world');

export function registerCompilerCommands(context: vscode.ExtensionContext): void {
	context.subscriptions.push(
		output,
		diagnostics,
		vscode.workspace.onDidCloseTextDocument(document => diagnostics.delete(document.uri)),
		vscode.commands.registerCommand('world.check', () => checkOrRun('check')),
		vscode.commands.registerCommand('world.run', () => checkOrRun('run')),
		vscode.commands.registerCommand('world.showOutput', () => output.show(true)),
	);
}

function activeDocument(): vscode.TextDocument | undefined {
	const editor = vscode.window.activeTextEditor;
	if (editor === undefined || editor.document.languageId !== 'world') {
		void vscode.window.showWarningMessage('Open a world.execute(me) file first.');
		return undefined;
	}
	return editor.document;
}

async function checkOrRun(mode: 'check' | 'run'): Promise<void> {
	const document = activeDocument();
	if (document === undefined) {
		return;
	}
	if (document.isUntitled) {
		void vscode.window.showWarningMessage('Save the file before running the compiler.');
		return;
	}

	const compiler = resolveCompiler();
	if (compiler === undefined) {
		void vscode.window.showWarningMessage(
			'No wec compiler found. Build compiler\\WorldCompiler.csproj or set "world.compilerPath".',
		);
		return;
	}

	if (document.isDirty && !(await document.save())) {
		return;
	}

	const args: string[] = [mode];
	if (mode === 'run') {
		const config = vscode.workspace.getConfiguration('world', document.uri);
		const format = config.get<string>('runOutput', 'verdict');
		if (format === 'detailed' || format === 'detailed-full') {
			args.push(`--${format}`);
		}
		for (const [input, value] of Object.entries(config.get<Record<string, string>>('runInputs', {}))) {
			args.push('--input', `${input}=${value}`);
		}
	}
	args.push(document.uri.fsPath);

	diagnostics.clear();
	output.clear();
	output.show(true);
	output.appendLine(`> ${[compiler, ...args].map(arg => /\s|;/.test(arg) ? `"${arg}"` : arg).join(' ')}`);

	try {
		const result = await exec(compiler, args, path.dirname(compiler));
		if (result.stdout.length > 0) {
			output.append(result.stdout);
		}
		if (result.stderr.length > 0) {
			output.append(result.stderr);
		}
		publishDiagnostics(document, result.stderr);
		output.appendLine(`[exit ${result.code}]`);
		if (result.code !== 0 && !/^.+:\d+:\d+: unproven: [^\r\n]*$/.test(result.stderr.trim())) {
			void vscode.window.showErrorMessage(`world.execute(me): ${mode} failed. See the output.`);
		}
	} catch (error) {
		output.appendLine(String(error));
		void vscode.window.showErrorMessage('world.execute(me): could not start the compiler.');
	}
}

/** `world.compilerPath`, then the usual build locations in each workspace root. */
function resolveCompiler(): string | undefined {
	const configured = vscode.workspace.getConfiguration('world').get<string>('compilerPath', '').trim();
	if (configured.length > 0) {
		return existsSync(configured) ? shortPath(configured) : undefined;
	}

	const relative = [
		'compiler/bin/Release/net10.0/wec.exe',
		'compiler/bin/Debug/net10.0/wec.exe',
		'../compiler/bin/Release/net10.0/wec.exe',
		'../compiler/bin/Debug/net10.0/wec.exe',
		'bin/Release/net10.0/wec.exe',
		'bin/Debug/net10.0/wec.exe',
	];
	for (const folder of vscode.workspace.workspaceFolders ?? []) {
		for (const suffix of relative) {
			const candidate = path.join(folder.uri.fsPath, suffix);
			if (existsSync(candidate)) {
				return shortPath(candidate);
			}
		}
	}
	return undefined;
}

/**
 * CoreCLR rejects an application path containing `;`, and this repository's
 * folder name ends with one. Resolve the 8.3 short path on Windows, exactly as
 * compiler/run.ps1 does.
 */
function shortPath(file: string): string {
	if (process.platform !== 'win32') {
		return file;
	}
	try {
		const result = execFileSync('cmd.exe', ['/d', '/c', `for %I in ("${file}") do @echo %~sI`], {
			encoding: 'utf8',
		});
		const short = result.trim();
		return short.length > 0 ? short : file;
	} catch {
		return file;
	}
}

function exec(file: string, args: string[], cwd: string): Promise<ExecResult> {
	return new Promise((resolve, reject) => {
		execFile(file, args, { cwd, windowsHide: true, maxBuffer: 8 * 1024 * 1024 }, (error, stdout, stderr) => {
			// a string code is a launch failure (ENOENT, EACCES); a number is the exit status
			if (error !== null && typeof error.code === 'string') {
				reject(error);
				return;
			}
			resolve({ code: error === null ? 0 : (error.code as number) ?? 1, stdout, stderr });
		});
	});
}

/** The compiler already writes `path:line:column: message`; reuse that shape. */
function publishDiagnostics(document: vscode.TextDocument, stderr: string): void {
	const items: vscode.Diagnostic[] = [];
	for (const line of stderr.split(/\r?\n/)) {
		const match = /^(.+):(\d+):(\d+): (.*)$/.exec(line);
		if (match === null) {
			continue;
		}
		const lineNumber = Math.max(0, Number(match[2]) - 1);
		const column = Math.max(0, Number(match[3]) - 1);
		const diagnostic = new vscode.Diagnostic(
			new vscode.Range(lineNumber, column, lineNumber, column + 1),
			match[4],
			match[4].startsWith('unproven: ') ? vscode.DiagnosticSeverity.Information : vscode.DiagnosticSeverity.Error,
		);
		diagnostic.source = 'world';
		items.push(diagnostic);
	}
	diagnostics.set(document.uri, items);
}
