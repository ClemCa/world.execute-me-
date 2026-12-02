$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$fso = New-Object -ComObject Scripting.FileSystemObject
$exe = Join-Path ($fso.GetFolder($root).ShortPath) 'compiler\bin\Release\net10.0\wec.exe'
if (-not (Test-Path -LiteralPath $exe)) {
    throw 'Build first: dotnet build compiler\WorldCompiler.csproj -c Release'
}

$temp = Join-Path ([IO.Path]::GetTempPath()) ('wec-tests-' + [Guid]::NewGuid())
[void](New-Item -Path $temp -ItemType Directory)
$file = Join-Path $temp 'test.world'
$stderr = Join-Path $temp 'stderr.txt'

function Write-Program([string]$source) {
    Set-Content -LiteralPath $file -Value $source -Encoding utf8
}

function Invoke-Wec([int]$exit, [string[]]$arguments) {
    # Windows PowerShell turns redirected native stderr into error records.
    $ErrorActionPreference = 'Continue'
    if ($arguments[0] -eq 'run') { $arguments += '--no-prompt' }
    $stdout = & $exe @arguments 2> $stderr
    if ($LASTEXITCODE -ne $exit) {
        $errorText = Get-Content -LiteralPath $stderr -Raw
        throw "Expected exit $exit, got $LASTEXITCODE for $arguments`n$stdout`n$errorText"
    }
    $stdout -join "`n"
}

function Assert-World([bool]$ok, [string]$message) {
    if (-not $ok) { throw $message }
}

try {
    $samplePath = Join-Path $root 'sample.world'
    $mainPath = Join-Path $root 'main.world'
    $sampleCheck = Invoke-Wec 0 @('check', $samplePath)
    Assert-World ($sampleCheck -match 'theorem delivery_establishes_receipt: proved') 'The sample theorem was not proved.'
    [void](Invoke-Wec 0 @('check', $mainPath))
    foreach ($presence in @('present', 'gone', 'unknown')) {
        $arguments = @('run', '--detailed-full', $samplePath)
        if ($presence -ne 'unknown') { $arguments += @('--input', "you.presence=$presence") }
        $sample = Invoke-Wec 0 $arguments | ConvertFrom-Json
        $delivered = $presence -eq 'present'
        $rehearsal = $sample.rehearsals[0]
        Assert-World ($rehearsal.verdict -eq 'true') 'The delivery rehearsal failed.'
        Assert-World ($rehearsal.truths -contains 'you has light') 'Missing local rehearsal gift.'
        Assert-World ($rehearsal.relationships -contains 'received_light(you)') 'Missing derived rehearsal receipt.'
        Assert-World (($sample.truths -contains 'you has light') -eq $delivered) 'Live gift ignored presence.'
        Assert-World (($sample.truths -contains 'i has light') -eq (-not $delivered)) 'Give did not move light.'
        Assert-World (($sample.relationships -contains 'delivered(i, you)') -eq $delivered) 'Delivery evidence disagrees with the live gift.'
        Assert-World (($sample.relationships -contains 'received_light(you)') -eq $delivered) 'Derived receipt disagrees with the live delivery.'
        Assert-World (@($sample.events | Where-Object name -eq 'light_sent').Count -eq [int]$delivered) 'The probe or rehearsal leaked a live event.'
        $expectedPresence = if ($presence -ne 'unknown') { $presence } else { $null }
        Assert-World ($sample.state.'you.presence' -eq $expectedPresence) 'Rehearsal changed the live input.'
    }

    $main = Invoke-Wec 0 @('run', '--detailed-full', $mainPath) | ConvertFrom-Json
    Assert-World ($main.state.'object.state' -eq 'initialized') 'The listener did not help initialize the object.'
    Assert-World ($main.truths -notcontains 'you has pieces') 'Initialization did not move the pieces.'
    Assert-World ($main.state.'you.presence' -eq 'gone') 'The rehearsed return changed the live ending.'
    Assert-World ($main.truths -contains 'me is isolated') 'Departure did not support isolation.'
    Assert-World (@($main.events | Where-Object name -eq 'refrain').Count -eq 5) 'Departure refrain count changed.'
    $challenge = $main.rehearsals | Where-Object premise -eq 'execute_order is command'
    Assert-World ($challenge.verdict -eq 'unproven' -and $challenge.recovery.verdict -eq 'true') 'The challenge should raise and recover within its rehearsal.'
    Assert-World ($main.verdict -eq 'true' -and $main.truths -contains 'i is trapped_in_love') 'The closing claim was not proved live.'
    Assert-World (@($main.events | Where-Object name -eq 'execution').Count -eq 14) 'Live execution refrain count changed.'
    [void](Invoke-Wec 2 @('run', $samplePath, '--input', 'you.presence=maybe'))
    [void](Invoke-Wec 2 @('run', $samplePath, '--input', 'you.presence=present', '--input', 'you.presence=gone'))

    Write-Program @'
slot torch.state: lit | out = lit
rule flame(x):
    x.state is lit => x has fire
slot fires: list<has fire> = [torch, torch]
slot currents: list<list<AC | DC>> = [[AC, DC], []]
slot samples: list<int> = unknown
claim(length(fires) == 2 and length(currents) == 2)
set samples = [-1, 2]

action snuff():
    switch torch.state from lit to out
    emit snuffed()

action clear():
    snuff()
    set fires = []

suppose torch.state is out:
    emit leaked()
    recover list_invalidated():
        claim(raised(list_invalidated()) and length(fires) == 2)

suppose trial is underway:
    snuff()
    recover list_invalidated():
        claim(torch.state is lit)

claim(can(clear()) and length(fires) == 2)
when can(snuff()):
    emit leaked()
clear()
claim(length(fires) == 0 and length(samples) == 2)
'@
    $lists = Invoke-Wec 0 @('run', '--detailed-full', $file) | ConvertFrom-Json
    foreach ($branch in $lists.rehearsals) {
        Assert-World ($branch.verdict -eq 'unproven' -and $branch.recovery.verdict -eq 'true') 'List invalidation must raise a recoverable exception in its own timeline.'
        Assert-World ($branch.state.'torch.state' -eq 'lit' -and @($branch.events).Count -eq 0) 'List invalidation leaked a change or event.'
    }
    Assert-World ($lists.state.currents[0][1] -eq 'DC' -and @($lists.state.currents[1]).Count -eq 0) 'Nested lists lost their shape in JSON.'
    Assert-World (@($lists.events).Count -eq 1 -and $lists.events[0].name -eq 'snuffed') 'List probes leaked events or rejected an atomic update.'

    Write-Program @'
given campfire is fire
slot fires: list<is fire> = [campfire]
set fires = [torch]
recover list_invalidated():
    claim(raised(list_invalidated()) and length(fires) == 1)
'@
    $admission = Invoke-Wec 1 @('run', '--detailed', $file) | ConvertFrom-Json
    Assert-World ($admission.verdict -eq 'unproven' -and $admission.recovery.verdict -eq 'true') 'Missing evidence did not reject a list assignment.'
    Assert-World ($admission.state.fires[0] -eq 'campfire') 'A rejected assignment replaced the previous list.'

    Write-Program @'
slot numbers: list<int> = [3, 1, 3]
slot total: int = 0
slot empty: set<int> = {}
slot pending: set<int> = unknown
slot nested: set<list<int>> = {[2, 1], [1, 2], [2, 1]}
slot copied: set<list<int>> = {}
slot unordered: set<set<int>> = {{2, 1}, {1, 2}}
claim(length(nested) == 2 and [2, 1] in nested and length(unordered) == 1 and {2, 1} in unordered)
claim(all(row in nested: length(row) == 2 and any(n in row: n == 1)))
claim(all(n in empty: n > 0) and any(n in numbers: n == 3) and 3 in numbers)
when any(n in empty: n > 0) or all(n in pending: n > 0) or any(n in pending: n > 0) or 1 in pending:
    emit leaked()
for n in numbers:
    emit visited(n)
    set total = total + n
    set numbers = []
claim(total == 7 and length(numbers) == 0)

action copy(row):
    set copied = {row}
    for value in row:
        emit copied_value(value)

action copy_rows():
    for row in nested:
        copy(row)
        when row in copied:
            emit copied_row()
    for item in empty:
        emit leaked()

claim(can(copy_rows()) and length(copied) == 0)
copy_rows()
claim([2, 1] in copied)
suppose trial is underway:
    for item in pending:
        emit leaked()
'@
    $collections = Invoke-Wec 0 @('run', '--detailed-full', $file) | ConvertFrom-Json
    Assert-World ((($collections.events | Where-Object name -eq 'visited').arguments -join ',') -eq '3,1,3') 'List enumeration did not use its entry value.'
    Assert-World ((($collections.events | Where-Object name -eq 'copied_value').arguments -join ',') -eq '1,2,2,1') 'Sets did not enumerate nested values deterministically.'
    Assert-World (@($collections.events | Where-Object name -eq 'copied_row').Count -eq 2) 'The action loop or nested membership test failed.'
    Assert-World (@($collections.events | Where-Object name -eq 'leaked').Count -eq 0) 'An unknown or empty collection proved the wrong condition.'
    Assert-World ($collections.rehearsals[0].verdict -eq 'unproven' -and @($collections.rehearsals[0].events).Count -eq 0) 'Enumerating an unknown collection must be unproven.'

    Write-Program @'
slot torch.state: lit | out = lit
rule flame(x):
    x.state is lit => x has fire
slot fires: set<has fire> = {torch, torch}
claim(length(fires) == 1 and all(source in fires: source has fire))
action snuff_all():
    for source in fires:
        switch source.state from lit to out
        emit snuffed(source)
suppose trial is underway:
    snuff_all()
    recover list_invalidated():
        claim(torch in fires and torch.state is lit)
when can(snuff_all()):
    emit leaked()
set fires = {}
claim(length(fires) == 0)
'@
    $sets = Invoke-Wec 0 @('run', '--detailed-full', $file) | ConvertFrom-Json
    Assert-World (@($sets.events).Count -eq 0 -and @($sets.rehearsals[0].events).Count -eq 0) 'Set invalidation leaked action effects.'
    Assert-World ($sets.rehearsals[0].verdict -eq 'unproven' -and $sets.rehearsals[0].recovery.verdict -eq 'true') 'Set invalidation must use the existing recovery mechanism.'

    Write-Program @'
relation ticket(id)
given ticket(1)
slot items: set<int> = {1}
action recurse():
    requires all(item in items: can(recurse()))
    remove ticket(1)
    recurse()
recurse()
'@
    [void](Invoke-Wec 1 @('check', $file))

    Write-Program @'
given i has light
given you has not warmth
slot i.current: AC | DC = AC
action move(actor, listener):
    actor give listener carrying light
    switch actor.current from AC to DC
    emit moved(actor, listener)
action fail(actor, listener):
    move(actor, listener)
    switch actor.current from AC to DC

when can(fail(i, you)):
    emit false_positive()
claim(can(move(i, you)))
claim(i.current is AC and i has light)
emit before()
fail(i, you)
emit after()
'@
    $failed = Invoke-Wec 1 @('run', '--detailed', $file) | ConvertFrom-Json
    Assert-World ($failed.verdict -eq 'error') 'A failed nested action did not return error.'
    Assert-World ($failed.state.'i.current' -eq 'AC') 'A failed action leaked a switch.'
    Assert-World ($failed.truths -contains 'i has light') 'A failed action consumed a payload.'
    Assert-World ($failed.truths -notcontains 'you has light') 'A failed action delivered a payload.'
    Assert-World ((@($failed.events).Count -eq 1) -and ($failed.events[0].name -eq 'before')) 'can or a failed action leaked events.'

    Write-Program @'
given i is lamp
slot i.current: AC | DC = AC
input you.presence: present | gone
when you.presence is not gone:
    emit assumed_presence()
suppose i is circle:
    switch i.current from AC to DC
    emit rehearsal()
    claim(you has circumference)
suppose i is not lamp:
    emit inconsistent()
claim(i.current is AC)
claim(i is circle)
'@
    $failed = Invoke-Wec 1 @('run', '--detailed-full', $file) | ConvertFrom-Json
    Assert-World ($failed.verdict -eq 'false') 'A claim manufactured its own evidence.'
    Assert-World ($failed.state.'i.current' -eq 'AC') 'A failed rehearsal changed live state.'
    Assert-World ($failed.truths -notcontains 'i is circle') 'The premise escaped the rehearsal.'
    Assert-World (@($failed.events).Count -eq 0) 'Unknown presence or a rehearsal event became live.'
    Assert-World ($failed.rehearsals[0].state.'i.current' -eq 'DC') 'A rehearsal lost its local history.'
    Assert-World ($failed.rehearsals[0].verdict -eq 'false') 'An unsupported local claim succeeded.'
    Assert-World ($failed.rehearsals[1].verdict -eq 'false') 'A contradictory rehearsal succeeded.'
    Assert-World (@($failed.rehearsals[1].events).Count -eq 0) 'A contradictory premise ran its body.'

    Write-Program @'
slot earth.population: present | absent = absent
slot receiver.power: on | off = off
slot rehearsal.power: off | on = off
rule inhabited():
    earth.population is present => earth has population
rule audible():
    earth has population and receiver.power is on => earth is able_to_hear
rule artificial():
    rehearsal.power is on => earth has artificial_signal

suppose earth.population is present:
    claim(earth has population)
    claim(earth is empty)

suppose earth.population is present:
    suppose receiver.power is on:
        switch rehearsal.power from off to on
        claim(earth is able_to_hear and earth has artificial_signal)
        emit rehearsed()

switch receiver.power from off to on
when earth is able_to_hear:
    emit too_early()
switch earth.population from absent to present
claim(earth is able_to_hear)
emit heard()
switch receiver.power from on to off
when earth is able_to_hear:
    emit stale_receiver()
switch receiver.power from off to on
claim(earth is able_to_hear)
switch earth.population from present to absent
when earth is able_to_hear or earth is not able_to_hear or earth has artificial_signal:
    emit leaked()
'@
    $reactive = Invoke-Wec 0 @('run', '--detailed-full', '--trace', $file) | ConvertFrom-Json
    $trace = Get-Content -LiteralPath $stderr -Raw
    Assert-World ($trace -match '\[world 0\] verified conditional claim: earth.population is present and receiver.power is on => earth is able_to_hear') 'The verified claim lost a nested premise.'
    Assert-World ($trace -match '\[world 0\] claim proven: earth is able_to_hear \(rehearsal claim') 'The conditional proof did not activate.'
    Assert-World ($trace -notmatch '\[world 0\] verified conditional claim:.*=> earth has artificial_signal') 'A rehearsal-only effect supplied a proof.'
    Assert-World ($trace -notmatch '\[world 0\] verified conditional claim:.*=> earth has population') 'A failed rehearsal published an earlier claim.'
    Assert-World (@($reactive.events).Count -eq 1 -and $reactive.events[0].name -eq 'heard' -and
        $reactive.truths -notcontains 'earth is able_to_hear' -and $reactive.truths -notcontains 'earth is not able_to_hear') 'Withdrawing a proof kept its conclusion, inferred its opposite, or rewrote event history.'
    Assert-World ($reactive.rehearsals[2].truths -contains 'earth has artificial_signal') 'Filtering proofs changed the rehearsal history.'

    Write-Program @'
slot earth.population: present | absent = absent
slot earth.receiver: on | off = off
rule population():
    earth.population is present => earth has population
rule local_hearing():
    earth has population => earth is able_to_hear
rule remote_hearing():
    earth.receiver is on => earth has remote_listener
rule remote_listener():
    earth has remote_listener => earth is able_to_hear
rule echo():
    earth is able_to_hear => earth is listening
rule feedback():
    earth is listening => earth is able_to_hear

suppose earth.population is present:
    claim(earth is able_to_hear)
suppose earth.receiver is on:
    claim(earth is able_to_hear)

switch earth.population from absent to present
claim(earth is able_to_hear and earth is listening)
switch earth.receiver from off to on
switch earth.population from present to absent
claim(earth is able_to_hear and earth is listening)
switch earth.population from absent to present
switch earth.receiver from on to off
claim(earth is able_to_hear and earth is listening)
switch earth.population from present to absent
when earth is able_to_hear or earth is not able_to_hear or earth is listening:
    emit stale()

switch earth.receiver from off to on
claim(earth is able_to_hear and earth is listening)
switch earth.receiver from on to off
when earth is able_to_hear or earth is not able_to_hear or earth is listening:
    emit stale()
'@
    $independent = Invoke-Wec 0 @('run', '--detailed-full', '--trace', $file) | ConvertFrom-Json
    $trace = Get-Content -LiteralPath $stderr -Raw
    foreach ($premise in 'earth.population is present', 'earth.receiver is on') {
        Assert-World ($trace -match "\[world 0\] verified conditional claim: $([regex]::Escape($premise)) => earth is able_to_hear") "Missing verified hearing proof from $premise."
    }
    Assert-World (@($independent.events).Count -eq 0 -and $independent.truths -notcontains 'earth is able_to_hear' -and
        $independent.truths -notcontains 'earth is not able_to_hear' -and $independent.truths -notcontains 'earth is listening') 'Independent hearing proofs or their feedback loop retained stale evidence.'

    Write-Program @'
slot receiver.power: on | off = off
slot network.state: open | closed = closed
rule hears():
    receiver.power is on => earth is able_to_hear
rule cannot_hear():
    network.state is open => earth is not able_to_hear
suppose receiver.power is on:
    claim(earth is able_to_hear)
suppose network.state is open:
    claim(earth is not able_to_hear)
switch receiver.power from off to on
switch network.state from closed to open
emit after_conflict()
'@
    $contradiction = Invoke-Wec 1 @('run', '--detailed-full', $file) | ConvertFrom-Json
    Assert-World ($contradiction.verdict -eq 'false' -and $contradiction.failure -match 'conflicting evidence:.*rehearsal claim.*rehearsal claim') 'Simultaneous opposing proofs did not invalidate the timeline.'
    Assert-World ($contradiction.state.'network.state' -eq 'closed' -and @($contradiction.events).Count -eq 0) 'A contradictory change committed or allowed execution to continue.'

    Write-Program @'
slot earth.population: present | absent = unknown
slot earth.receiver: on | off = off
slot greeting: unsent | sent = unsent
action say_hello():
    requires earth.population is present and earth.receiver is on
    switch greeting from unsent to sent
    emit hello()

suppose earth.population is present:
    suppose earth.receiver is on:
        claim(predicted_greeting is sent from say_hello() => greeting is sent)
        assert(greeting is unsent)
        say_hello()
        assert(greeting is sent)

assert(earth.population is present and earth.receiver is on => predicted_greeting is sent)
assert(greeting is unsent)
switch earth.population from unknown to present
when predicted_greeting is sent:
    emit leaked()
switch earth.receiver from off to on
assert(predicted_greeting is sent and greeting is unsent)
say_hello()
when predicted_greeting is sent or predicted_greeting is not sent:
    emit stale()
switch greeting from sent to unsent
assert(predicted_greeting is sent)
switch earth.population from present to absent
when predicted_greeting is sent or predicted_greeting is not sent:
    emit stale()
'@
    $prediction = Invoke-Wec 0 @('run', '--detailed-full', $file) | ConvertFrom-Json
    Assert-World (@($prediction.events).Count -eq 1 -and $prediction.events[0].name -eq 'hello' -and
        @($prediction.rehearsals[1].events).Count -eq 1) 'A prediction ran effects outside its probe or kept stale support.'

    Write-Program @'
slot receiver: on | off = off
rule hearing():
    receiver is on => earth is listening
suppose receiver is on:
    assert(earth is listening)
assert(receiver is on => earth is listening)
'@
    $local = Invoke-Wec 1 @('run', '--detailed-full', $file) | ConvertFrom-Json
    Assert-World ($local.verdict -eq 'false' -and $local.rehearsals[0].verdict -eq 'true') 'A local assertion registered a conditional proof.'

    Write-Program @'
slot population: present | absent = unknown
slot receiver: on | off = on
slot backup: on | off = off
slot prediction: unsent | sent = unsent
slot actual: unsent | sent = unsent
rule expected():
    prediction is sent => greeting is expected
suppose population is present:
    suppose backup is on:
        switch prediction from unsent to sent
        claim(prediction is sent)
suppose population is present:
    when receiver is on:
        switch actual from unsent to sent
        switch prediction from unsent to sent
        claim(prediction is sent)
assert(population is present and receiver is on => prediction is sent)
assert(population is present and backup is on => prediction is sent)
assert(prediction is unsent and actual is unsent)
switch population from unknown to present
assert(prediction is sent and greeting is expected and actual is unsent)
switch backup from off to on
switch receiver from on to off
assert(prediction is sent)
switch backup from on to off
assert(prediction is unsent and actual is unsent)
when greeting is expected:
    emit stale()
switch receiver from off to on
assert(prediction is sent)
switch population from present to absent
assert(prediction is unsent)
'@
    $slotProof = Invoke-Wec 0 @('run', '--detailed-full', $file) | ConvertFrom-Json
    Assert-World (@($slotProof.events).Count -eq 0 -and $slotProof.state.prediction -eq 'unsent') 'An implicit slot proof left stale state or events.'

    Write-Program @'
input observation: present | absent
slot population: present | absent = unknown
slot prediction: unsent | sent = unknown
slot status: unknown | ready = unknown
assert(observation is unknown and status is unknown)
suppose population is present:
    switch prediction from unknown to sent
    claim(prediction is sent)
assert(prediction is unknown)
switch population from unknown to present
assert(prediction is sent and prediction is not unknown)
switch population from present to absent
assert(prediction is unknown)
when prediction is sent or prediction is unsent:
    emit unexpected()
'@
    $unknown = Invoke-Wec 0 @('run', '--detailed', $file) | ConvertFrom-Json
    Assert-World ($null -eq $unknown.state.prediction -and $unknown.state.status -eq 'unknown' -and
        @($unknown.events).Count -eq 0) 'Unknown slot state was confused with a domain value.'

    Write-Program @'
slot population: present | absent = unknown
slot receiver: on | off = on
slot prediction: unsent | sent = unsent
action send():
    requires population is present and receiver is on
    emit hello()
suppose population is present:
    when can(send()):
        switch prediction from unsent to sent
        claim(prediction is sent)
switch population from unknown to present
assert(prediction is sent)
switch receiver from on to off
assert(prediction is unsent)
switch receiver from off to on
assert(prediction is sent)
'@
    $probeGuard = Invoke-Wec 0 @('run', '--detailed', $file) | ConvertFrom-Json
    Assert-World (@($probeGuard.events).Count -eq 0) 'A conditional can guard emitted a live event.'

    Write-Program @'
slot first: on | off = off
slot second: on | off = off
slot prediction: unsent | sent = unsent
suppose first is on:
    switch prediction from unsent to sent
    claim(prediction is sent)
suppose second is on:
    claim(prediction is unsent)
switch first from off to on
switch second from off to on
'@
    $slotConflict = Invoke-Wec 1 @('run', '--detailed', $file) | ConvertFrom-Json
    Assert-World ($slotConflict.verdict -eq 'false' -and $slotConflict.failure -match 'projected as both' -and
        $slotConflict.state.second -eq 'off' -and $slotConflict.state.prediction -eq 'sent') 'Conflicting slot proofs did not invalidate the timeline atomically.'

    Write-Program @'
given i has light
given i is lamp
given them has not light
slot i.current: AC | DC = AC
rule warmth(x):
    x is lamp and x.current is AC => x has warmth
rule radiant(x):
    x has light and x has warmth => x is radiant
claim(i is radiant)
when can(i give them carrying light) or can(i give them carrying warmth):
    emit incorrect()
i share you carrying light
you share i carrying light
i grant keeper carrying light
i give archive carrying light
when i has light or you has light:
    emit cycle()
archive give i carrying light
claim(you has light and keeper has light)
i share you carrying warmth
claim(you has warmth)
switch i.current from AC to DC
when i is radiant or you has warmth:
    emit stale()
'@
    $world = Invoke-Wec 0 @('run', '--detailed', $file) | ConvertFrom-Json
    Assert-World (@($world.events).Count -eq 0) 'Transfer conflict, rule invalidation, or share cycle produced a false positive.'

    Write-Program @'
given i is notable; given you is shell
given n is 001
claim(i is notable or i is circle and you is lamp)
claim(you is shell and n is 1)
'@
    [void](Invoke-Wec 0 @('run', $file))
    foreach ($source in @(
        'giveni is lamp',
        'given i is notlamp; claim(i is not lamp)',
        'given i is 1lamp',
        'claim(i is lamp and typo or you is shell)',
        'claim(i is lamp andyou is shell)',
        'switch missing from A to B',
        'claim(can(unknown()))'
    )) {
        if ($source -eq 'given i is notlamp; claim(i is not lamp)') {
            Write-Program $source
            [void](Invoke-Wec 0 @('check', $file))
            [void](Invoke-Wec 1 @('run', $file))
        } else {
            Write-Program $source
            [void](Invoke-Wec 1 @('check', $file))
        }
    }
    Write-Program @'
action cycle():
    requires can(cycle())
    emit invalid()
'@
    [void](Invoke-Wec 1 @('check', $file))
    Write-Program @'
input you.presence: present | gone
switch you.presence from gone to present
'@
    [void](Invoke-Wec 1 @('check', $file))

    Write-Program @'
slot lamp.power: off | on = off
action reject(x):
    emit never_committed()
    raise invalid(x)
action forward(x):
    reject(x)
when can(forward(i)):
    emit probe_leaked()
suppose i is eggplant:
    switch lamp.power from off to on
    forward(i)
    emit unreachable()
    recover invalid(i):
        claim(raised(invalid(i)) and lamp.power is off)
        when i is eggplant:
            emit premise_leaked()
        claim(i is eggplant)
suppose i is lamp:
    raise invalid(i)
    recover invalid(you):
        emit wrong_match()
emit parent_continues()
recover invalid(i):
    emit child_bubbled()
'@
    $result = Invoke-Wec 0 @('run', '--detailed-full', $file) | ConvertFrom-Json
    $branch = $result.rehearsals[0]
    Assert-World ($result.verdict -eq 'true' -and $null -eq $result.recovery -and
        @($result.events).Count -eq 1 -and $result.events[0].name -eq 'parent_continues') 'A child exception or probe escaped.'
    Assert-World ($branch.verdict -eq 'unproven' -and $branch.exception.arguments[0] -eq 'i' -and
        @($branch.events).Count -eq 0 -and $branch.state.'lamp.power' -eq 'on') 'Nested action lost its reason or leaked effects.'
    Assert-World ($branch.recovery.verdict -eq 'false' -and $branch.recovery.failure -match 'no evidence for i is eggplant' -and
        @($branch.recovery.events).Count -eq 0) 'Recovery inherited timeline state or premise.'
    Assert-World ($null -eq $result.rehearsals[1].recovery) 'Recovery matched the wrong arguments.'

    foreach ($source in @(
        "recover invalid():`n    emit caught()`nemit continues()",
        "when i is lamp:`n    recover invalid():`n        emit caught()",
        "recover invalid():`n    recover invalid():`n        emit caught()"
    )) {
        Write-Program $source
        [void](Invoke-Wec 1 @('check', $file))
    }
    foreach ($example in 'cogito', 'components', 'election') {
        $program = Join-Path $root "examples\$example.world"
        [void](Invoke-Wec 0 @('check', $program))
        [void](Invoke-Wec 0 @('run', $program))
    }

    Write-Program @'
world links:
    entity lamp:
        is private
        slot power: on | off = on
    relation edge(x, y)
    relation path(x, y)
    given edge(a, b)
    given edge(b, a)
    rule seed(x, y):
        edge(x, y) => path(x, y)
    rule extend(x, y, z):
        path(x, y) and edge(y, z) => path(x, z)
action drain():
    when lamp.power is on:
        switch lamp.power from on to off
        finish()
action finish():
    drain()
drain()
claim(lamp is private and lamp.power is off and exists(lamp))
suppose lamp is bright:
    remove edge(a, b)
    when path(a, a):
        emit stale()
claim(path(a, a))
'@
    $result = Invoke-Wec 0 @('run', '--detailed-full', $file) | ConvertFrom-Json
    Assert-World ($result.rehearsals[0].verdict -eq 'true' -and @($result.rehearsals[0].events).Count -eq 0) 'Recursive relation survived loss of its base.'

    foreach ($bad in @(
        "relation r(x)`ngiven r(i)`ntheorem unsound():`n    prove r(i)",
        "relation r(x)`nrule generate(x):`n    r(x) => some y where r(y)",
        "relation r(x)`ntheorem identity(x):`n    given r(x)`n    prove exists(i)",
        "relation r(x)`ntheorem incomplete(x):`n    cases x: ada | ben`n    given r(ada)`n    prove r(x)",
        "slot lamp.power: on | off = on`naction cycle():`n    when lamp.power is on:`n        switch lamp.power from on to off`n        switch lamp.power from off to on`n        cycle()"
    )) {
        Write-Program $bad
        [void](Invoke-Wec 1 @('check', $file))
    }
    Write-Program @'
relation link(x, y)
given link(a, b)
action consume(x, y):
    when link(x, y):
        remove link(x, y)
        again(y, x)
action again(x, y):
    consume(x, y)
consume(a, b)
when link(a, b):
    emit stale()
'@
    $result = Invoke-Wec 0 @('run', '--detailed', $file) | ConvertFrom-Json
    Assert-World (@($result.events).Count -eq 0) 'Finite tuple-consuming recursion left a stale link.'
    Write-Program @'
slot i.gender: F | M = unknown
slot i.literal: unknown | F = unknown
claim(i.literal is unknown)
when i.gender is F or i.gender is not F:
    emit guessed()
suppose i.literal is F:
    switch i.gender from unknown to M
    claim(i.gender is M)
'@
    $result = Invoke-Wec 0 @('run', '--detailed-full', $file) | ConvertFrom-Json
    Assert-World ($null -eq $result.state.'i.gender' -and @($result.events).Count -eq 0) 'Unknown slot supplied evidence.'
    Assert-World ($result.rehearsals[0].state.'i.gender' -eq 'M') 'First assignment failed inside rehearsal.'
    Write-Program "slot x: A | B = unknown`nswitch x from unknown to A`nswitch x from unknown to B"
    [void](Invoke-Wec 1 @('run', $file))
    Write-Program "slot x: A | B = unknown`nswitch x from A to unknown"
    [void](Invoke-Wec 1 @('check', $file))

    Write-Program @'
input change: int
slot account.balance: int = unknown
slot fee: 0 | 3 = 3

rule nonzero(owner):
    owner.balance is not 0 => owner has funds

action credit(owner, bonus):
    requires bonus >= 0
    set owner.balance = change + (bonus - fee)

when account.balance != 0:
    emit invented()
claim(can(credit(account, 100000000000000000000)))
when account.balance != 0:
    emit leaked()
credit(account, 100000000000000000000)
claim(account.balance == 99999999999999999995 and account.balance is not 0 and account has funds)
claim(9-3-2 == 4 and 2 < 3 and 3 <= 3 and 4 > 3)
claim((9 - 3) - 2 == 4 and (1 + (2 + 3)) == 6)
'@
    $result = Invoke-Wec 0 @('run', '--detailed', '--input', 'change=-002', $file) | ConvertFrom-Json
    Assert-World ($result.state.'account.balance' -eq '99999999999999999995' -and @($result.events).Count -eq 0) 'Integer arithmetic or unknown comparison failed.'
    [void](Invoke-Wec 2 @('run', '--input', 'change=1.5', $file))
    [void](Invoke-Wec 1 @('run', $file))

    foreach ($bad in @(
        "input x: int`nset x = 1",
        "slot x: A | B = A`nclaim(x > 0)",
        "slot x: int = 0`naction cycle():`n    set x = x + 1`n    cycle()"
    )) {
        Write-Program $bad
        [void](Invoke-Wec 1 @('check', $file))
    }

    Write-Program @'
slot x: int = 0
input delta: int
action adjust():
    set x = 1
    emit pending()
    set x = x + delta
adjust()
'@
    $result = Invoke-Wec 1 @('run', '--detailed', $file) | ConvertFrom-Json
    Assert-World ($result.state.x -eq '0' -and @($result.events).Count -eq 0) 'Failed arithmetic did not roll back its action.'

    Write-Program @'
input offset: float
slot measured: float = unknown
slot multiplier: int = 2
action calibrate(base):
    requires offset >= -1.25e-1
    set measured = base + (multiplier + offset)
calibrate(0.5)
claim(measured == 2.625 and measured is 2.6250 and measured is not 3.0)
claim(100000000000000000001 > 1e20 and -1.5 < -1 and 1 == 1.0)
claim(0.1 + 0.2 != 0.3)
switch measured from 2.625 to 3.0
set measured = 4
claim(measured is 4.0)
'@
    $result = Invoke-Wec 0 @('run', '--detailed', '--input', 'offset=1.25e-1', $file) | ConvertFrom-Json
    Assert-World ($result.state.measured -ceq '4.0') 'Float state lost its type.'
    foreach ($invalid in @('NaN', 'Infinity', '1e999')) {
        [void](Invoke-Wec 2 @('run', '--input', "offset=$invalid", $file))
    }
    Write-Program 'claim(1e999 > 0)'
    [void](Invoke-Wec 1 @('check', $file))
    Write-Program "slot x: float = 1e308`nset x = x + 1e308"
    $result = Invoke-Wec 1 @('run', '--detailed', $file) | ConvertFrom-Json
    Assert-World ($result.state.x -eq '1E+308') 'Floating-point overflow changed the slot.'
    Write-Program "slot x: int = 1`nset x = 2.0"
    $result = Invoke-Wec 1 @('run', '--detailed', $file) | ConvertFrom-Json
    Assert-World ($result.state.x -eq '1') 'Float was implicitly converted to int.'

    Write-Program @'
input missing: float
slot tolerance: float = 0.25
claim(0.1 + 0.2 == 0.3 +- 1e-10 and 0.1 + 0.2 ~= 0.3)
claim(1.0 ~= 1.0000000000000002)
claim(1.0 == 1.25 +-tolerance and 1 + -2 == -1 +- 0)
claim(100000000000000000001 == 1e20 +- 1)
claim(-1e308 == 1e308 +- (1e308 + 0.0) or 1 ~= 1)
when 100000000000000000001 ~= 1e20 or 1 == 1 +- missing or 1 == 1 +- -1:
    emit spurious()
when -1e308 == 1e308 +- 1e308 or 1 == 1.25 +- 0.24999999999999997 or 1.0 ~= 1.0000000000000004:
    emit spurious()
'@
    $result = Invoke-Wec 0 @('run', '--detailed', $file) | ConvertFrom-Json
    Assert-World (@($result.events).Count -eq 0) 'Approximate equality used an invalid or insufficient tolerance.'
    Write-Program 'claim(1 ~= 1 +- 0)'
    [void](Invoke-Wec 1 @('check', $file))
    Write-Program @'
world workshop:
    record Meter:
        amps: int
        mode: AC | DC
        readings: list<int>
        source: has fire
    record Panel:
        meter: record Meter
        spare: set<record Meter>
    given torch has fire
    entity bench:
        slot panel: record Panel = Panel{meter: Meter{amps: 10, mode: AC, readings: [3, 7], source: torch}, spare: {}}
    slot meters: set<record Meter> = {Meter{source: torch, readings: [3, 7], mode: AC, amps: 10}, Meter{amps: 10, mode: AC, readings: [3, 7], source: torch}}
    slot saved: list<record Meter> = []
    slot total: int = 0
    slot pending: record Panel = unknown
    action save(m):
        requires m.mode is AC and m.amps == 10 and length(m.readings) == 2
        set saved = [m]
        set total = total + m.amps
        emit saved(m)
when pending.meter.mode is not AC:
    emit unexpected()
claim(bench.panel.meter.amps is not 11 and bench.panel.meter.source has fire)
claim(bench.panel.meter in meters and length(meters) == 1)
for meter in meters:
    save(meter)
    for reading in meter.readings:
        set total = total + reading
claim(all(meter in saved: meter.amps == 10 and any(r in meter.readings: r == 7)))
set pending = Panel{meter: bench . panel . meter, spare: {}}
claim(pending.meter in saved and total == 20)
'@
    $records = Invoke-Wec 0 @('run', '--detailed-full', $file) | ConvertFrom-Json
    Assert-World ($records.state.'bench.panel'.meter.amps -eq '10') 'Record fields were not serialized as nested properties.'
    Assert-World (@($records.state.meters).Count -eq 1) 'Record field ordering affected set deduplication.'
    Assert-World (@($records.events).Count -eq 1 -and $records.events[0].name -eq 'saved') 'Record field reads or action bindings were incorrect.'

    Write-Program @'
record Holder:
    owner: has fire
slot live: record Holder = Holder{owner: torch}
given torch has fire
action relocate():
    torch give lamp carrying fire
    emit relocated()
action replace():
    relocate()
    set live = Holder{owner: lamp}
suppose rehearsal is running:
    relocate()
    recover record_invalidated():
        claim(raised(record_invalidated()) and live.owner has fire)
claim(can(replace()) and live.owner has fire)
replace()
claim(lamp has fire and live.owner has fire)
'@
    $records = Invoke-Wec 0 @('run', '--detailed-full', $file) | ConvertFrom-Json
    Assert-World ($records.state.live.owner -eq 'lamp' -and @($records.events).Count -eq 1) 'Record replacement did not commit atomically.'
    Assert-World ($records.rehearsals[0].state.live.owner -eq 'torch' -and @($records.rehearsals[0].events).Count -eq 0) 'Record invalidation leaked action effects.'
    Assert-World ($records.rehearsals[0].exception.name -eq 'record_invalidated' -and $records.rehearsals[0].recovery.verdict -eq 'true') 'Record invalidation did not recover from the entry world.'

    Write-Program @'
record Holder:
    owner: is lit
slot torch.state: lit | dark = lit
slot holders: list<record Holder> = [Holder{owner: torch.state}]
suppose torch.state is dark:
    emit unexpected()
    recover list_invalidated():
        claim(all(holder in holders: holder.owner is lit))
claim(torch.state is lit)
'@
    $records = Invoke-Wec 0 @('run', '--detailed-full', $file) | ConvertFrom-Json
    Assert-World ($records.rehearsals[0].exception.name -eq 'list_invalidated' -and $records.rehearsals[0].recovery.verdict -eq 'true') 'A hypothetical premise invalidated a nested record without recovery.'
    Assert-World (@($records.rehearsals[0].events).Count -eq 0) 'The body ran after its hypothetical premise invalidated a nested record.'

    foreach ($example in @(
        @{ Declaration = 'slot p: record Point = Point{x: 1, x: 2}'; Error = 'duplicate field' },
        @{ Declaration = 'slot p: record Point = Point{}'; Error = 'missing field' },
        @{ Declaration = 'slot p: record Point = Point{z: 1}'; Error = 'unknown field' },
        @{ Declaration = 'slot p: record Point = Point{x: red}'; Error = 'outside the item domain' },
        @{ Declaration = 'slot p: record Point = Other{x: 1}'; Error = 'expected a Point record' },
        @{ Declaration = 'slot p: list<record Missing> = []'; Error = 'unknown record type' }
    )) {
        Write-Program "record Point:`n    x: int`n$($example.Declaration)"
        [void](Invoke-Wec 1 @('check', $file))
        $diagnostic = (Get-Content -LiteralPath $stderr -Raw) -replace '\s+', ' '
        Assert-World ($diagnostic -match $example.Error) "Missing diagnostic: $($example.Error)`n$diagnostic"
    }

    Write-Program @'
record Shelf:
    books: list<int>
slot shelves: list<record Shelf> = [Shelf{books: [1]}]
for shelf in shelves:
    when length(shelf.books) == 1:
        emit found()
    when any(book in shelf: book == 1):
        emit unexpected()
'@
    $records = Invoke-Wec 0 @('run', '--detailed-full', $file) | ConvertFrom-Json
    Assert-World (@($records.events).Count -eq 1 -and $records.events[0].name -eq 'found') 'A record binding was treated as a collection.'

    Write-Program @'
slot values: list<int> = 0..10
slot nested: list<list<int>> = [-2 .. 2, 3..3, 5..2]
slot large: list<int> = 9223372036854775808..9223372036854775810
claim(length(values) == 10 and 0 in values and 9 in values)
claim([-2, -1, 0, 1] in nested and [] in nested)
when 10 in values:
    emit unexpected()
set values = -1..2
for value in values:
    emit saw(value)
claim(length(values) == 3 and 9223372036854775809 in large)
'@
    $ranges = Invoke-Wec 0 @('run', '--detailed-full', $file) | ConvertFrom-Json
    Assert-World (($ranges.events.arguments -join ',') -eq '-1,0,1') 'Range assignment did not enumerate in order.'
    Assert-World ($ranges.state.nested[1].Count -eq 0 -and $ranges.state.nested[2].Count -eq 0) 'Equal or descending bounds did not produce empty lists.'

    Write-Program 'slot values: list<int> = 0..100001'
    [void](Invoke-Wec 1 @('check', $file))
    $diagnostic = (Get-Content -LiteralPath $stderr -Raw) -replace '\s+', ' '
    Assert-World ($diagnostic -match 'at most 100000 items') 'An oversized range did not report its limit.'

    foreach ($declaration in @(
        'slot values: list<int> = 0..2.5',
        'slot values: list<int> = 0...2',
        'slot values: set<int> = 0..2'
    )) {
        Write-Program $declaration
        [void](Invoke-Wec 1 @('check', $file))
    }

    Write-Output 'World compiler regression tests passed.'
} finally {
    Remove-Item -LiteralPath @($file, $stderr) -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $temp
}
