/** Local source index. Offsets are UTF-16, like VS Code's document offsets. */
export interface Token {
	text: string;
	start: number;
	end: number;
}

export interface SymbolInfo {
	name: string;
	kind: string;
	label: string;
	token: Token;
	parameters: string[];
	uses: Token[];
}

interface Statement {
	tokens: Token[];
	scope?: SymbolInfo;
}

export const help: Record<string, string> = {
	world: 'Declare the starting world. Loading it does not execute a timeline.',
	entity: 'Group starting facts and cells under one entity name.',
	relation: 'Declare a named relationship with positional participants.',
	theorem: 'Check an implication using its local premises, independently of the example givens.',
	prove: 'State the goal that the theorem must establish.',
	cases: 'Check every listed value of a theorem parameter.',
	some: 'Bind an existential witness; its identity need not be known.',
	where: 'Specify the relationship an existential witness must satisfy.',
	exists: 'An established relationship witnesses the existence of each participant.',
	action: 'Define an atomic operation. A failed call does not commit its effects.',
	rule: 'Derive a conclusion while its premises hold.',
	given: 'Supply initial evidence, or a local premise inside a theorem.',
	input: 'Declare a read-only observation. Unspecified observations are unknown.',
	slot: 'Declare a mutable cell with a domain and an initial value.',
	int: 'Use signed whole numbers as the domain of a slot or input.',
	float: 'Use finite double-precision values as the domain of a slot or input. Write a decimal point or exponent.',
	assert: 'Check a condition or a recorded implication without exporting a proof.',
	claim: 'Check current evidence. In suppose, a verified claim can export a conditional proof.',
	can: 'Test whether an action or transfer can complete without committing its effects.',
	when: 'Execute in the current timeline only if the condition is proved.',
	suppose: 'Explore a premise in an isolated child timeline.',
	recover: 'End a timeline with a separate conclusion about a matching exception.',
	raised: 'Check the exact exception supplied as recovery evidence.',
	raise: 'Collapse this timeline with a domain exception.',
	switch: 'Change a slot only if it holds the specified outgoing value.',
	set: 'Evaluate a numeric expression and store the result in an int or float slot.',
	requires: 'Check an action precondition before its effects.',
	emit: 'Record an event; an event is not a fact.',
	repeat: 'Run the body a fixed number of times on the current timeline.',
	add: 'Add direct evidence for a relationship.',
	remove: 'Remove direct relationship evidence and recompute derived relationships.',
	give: 'Move a held property to the recipient.',
	grant: 'Give the recipient an independent copy of a property.',
	share: 'Expose a property to a recipient while the source has it.',
	is: 'Test or describe a value or property. In a condition, `is unknown` checks whether a scalar slot or input has no known value, unless `unknown` is in its domain.',
	has: 'Describe possession of a named property.',
	not: 'Explicit negation. Missing evidence alone does not prove it.',
	and: 'Require both conditions.', or: 'Require at least one alternative.',
	carrying: 'Name the payload of a transfer.', from: 'Specify the outgoing slot value.',
	to: 'Specify the incoming slot value.',
};

export class SourceIndex {
	readonly symbols: SymbolInfo[] = [];
	readonly bindings = new Map<number, SymbolInfo>();
	private readonly globals = new Map<string, SymbolInfo>();
	private readonly locals = new Map<SymbolInfo, Map<string, SymbolInfo>>();
	private readonly scopes: { start: number; end: number; scope: SymbolInfo }[] = [];

	constructor(source: string) {
		const statements: Statement[] = [];
		const stack: { indent: number; symbol: SymbolInfo }[] = [];
		let offset = 0;
		for (const raw of source.split(/(?<=\n)/)) {
			const code = raw.split('//', 1)[0];
			const indent = code.search(/\S/);
			if (indent >= 0) {
				while (stack.length && stack[stack.length - 1].indent >= indent) stack.pop();
			}
			const scope = stack.find(frame => /^(action|theorem|rule)$/.test(frame.symbol.kind))?.symbol;
			if (scope) {
				const end = offset + raw.length + (raw.endsWith('\n') ? 0 : 1);
				this.scopes.push({start: offset, end, scope});
			}
			if (indent >= 0) {
				const entity = stack.find(frame => frame.symbol.kind === 'entity')?.symbol;
				for (const part of code.matchAll(/[^;\r\n]+/g)) {
					const tokens = Array.from(part[0].matchAll(/[A-Za-z_]\w*|\d+|=>|[^\s]/g), m => {
						const start = offset + part.index! + m.index!;
						return { text: m[0], start, end: start + m[0].length };
					});
					if (!tokens.length) continue;
					const st = {tokens, scope};
					statements.push(st);
					const [first, name] = tokens;
					if (!name || !/^[A-Za-z_]/.test(name.text)) continue;
					if (/^(world|entity|relation|theorem|action|rule|slot|input)$/.test(first.text)) {
						let full = name.text;
						let end = name.end;
						if (/^(slot|input)$/.test(first.text)) {
							for (let i = 2; tokens[i]?.text === '.' && tokens[i+1]; i += 2) {
								full += '.' + tokens[i+1].text;
								end = tokens[i+1].end;
							}
							if (entity) full = entity.name + '.' + full;
						}
						const token = { ...name, end };
						const symbol = this.define(first.text, full, token, part[0].trim());
						for (const t of tokens.filter(t => t.start >= token.start && t.end <= token.end))
							this.bindings.set(t.start, symbol);
						if (tokens[2]?.text === '(') {
							for (const t of tokens.slice(3)) {
								if (t.text === ')') break;
								if (t.text === ',') continue;
								symbol.parameters.push(t.text);
								this.defineLocal(symbol, t);
							}
						}
						if (tokens.at(-1)?.text === ':') stack.push({indent, symbol});
					} else if (first.text === 'raise' && !this.lookup('exception', name.text)) {
						this.define('exception', name.text, name, part[0].trim());
					} else if (first.text === 'emit' && !this.lookup('event', name.text)) {
						this.define('event', name.text, name, part[0].trim());
					}
				}
			}
			offset += raw.length;
		}
		for (const st of statements) this.resolve(st);
	}

	private define(kind: string, name: string, token: Token, label: string): SymbolInfo {
		const symbol = {kind, name, token, label, uses: [token], parameters: []};
		this.symbols.push(symbol);
		this.globals.set(kind + ':' + name, symbol);
		this.bindings.set(token.start, symbol);
		return symbol;
	}

	private defineLocal(owner: SymbolInfo, token: Token) {
		const vars = this.locals.get(owner) ?? new Map<string, SymbolInfo>();
		const local = {kind: 'parameter', name: token.text, token, label: `${token.text} in ${owner.label}`, uses: [token], parameters: []};
		vars.set(token.text, local);
		this.locals.set(owner, vars);
		this.bindings.set(token.start, local);
	}

	lookup(kind: string, name: string) { return this.globals.get(kind + ':' + name); }

	visible(offset: number) {
		const scope = this.scopes.find(s => s.start <= offset && offset < s.end)?.scope;
		return [...this.symbols, ...(scope ? this.locals.get(scope)?.values() ?? [] : [])];
	}

	private resolve({tokens, scope}: Statement) {
		const first = tokens[0].text;
		const calls: string[] = [];
		const witness = tokens.findIndex(t => t.text === 'some');
		let localWitness: SymbolInfo | undefined;
		if (witness >= 0 && tokens[witness+1] && tokens[witness+2]?.text === 'where') {
			const token = tokens[witness+1];
			localWitness = {name: token.text, token, kind: 'witness', label: `some ${token.text}`, uses: [token], parameters: []};
			this.bindings.set(token.start, localWitness);
		}
		for (let i = 0; i < tokens.length; i++) {
			const t = tokens[i];
			if (t.text === '(') { calls.push(tokens[i-1]?.text ?? ''); continue; }
			if (t.text === ')') { calls.pop(); continue; }
			if (this.bindings.has(t.start) || !/^[A-Za-z_]/.test(t.text)) continue;
			let symbol: SymbolInfo | undefined;
			if (tokens[i+1]?.text === '(') {
				const parent = calls.at(-1);
				let kind = 'relation';
				if (parent === 'raised' || (i === 1 && (first === 'raise' || first === 'recover'))) kind = 'exception';
				else if (i === 1 && first === 'emit') kind = 'event';
				else if (parent === 'can' || (i === 0 && scope?.kind !== 'rule')) kind = 'action';
				symbol = this.lookup(kind, t.text);
			} else {
				symbol = localWitness && i > witness + 1 && localWitness.name === t.text ? localWitness : undefined;
				if (scope && tokens[i-1]?.text !== '.') symbol ??= this.locals.get(scope)?.get(t.text);
				let path = t.text;
				let endIndex = i;
				while (tokens[endIndex+1]?.text === '.' && tokens[endIndex+2]) {
					endIndex += 2;
					path += '.' + tokens[endIndex].text;
				}
				const cell = this.lookup('slot', path) ?? this.lookup('input', path);
				if (!symbol && cell) {
					cell.uses.push({...t, end: tokens[endIndex].end});
					for (; i <= endIndex; i++) this.bindings.set(tokens[i].start, cell);
					i--;
					continue;
				}
				if (!symbol && tokens[i-1]?.text !== '.') symbol = this.lookup('entity', t.text);
			}
			if (symbol) {
				this.bindings.set(t.start, symbol);
				symbol.uses.push(t);
			}
		}
	}
}
