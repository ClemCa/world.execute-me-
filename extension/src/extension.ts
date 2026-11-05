import * as vscode from 'vscode';
import { registerCompilerCommands } from './compiler';
import { registerOutline } from './outline';

//! the extension is deliberately small. the language has a fixed grammar, so
//! colouring is declarative (TextMate) and the runtime only adds the parts a
//! grammar cannot express: the outline, folding, and the compiler commands.
export function activate(context: vscode.ExtensionContext): void {
	registerOutline(context);
	registerCompilerCommands(context);
}

export function deactivate(): void { }
