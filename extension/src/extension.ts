import * as vscode from 'vscode';
import { registerCompilerCommands } from './compiler';
import { registerOutline } from './outline';
import { registerEditor } from './editor';

export function activate(context: vscode.ExtensionContext): void {
	registerEditor(context);
	registerOutline(context);
	registerCompilerCommands(context);
}

export function deactivate(): void { }
