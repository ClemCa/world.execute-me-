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
    Write-Output 'World compiler regression tests passed.'
} finally {
    Remove-Item -LiteralPath @($file, $stderr) -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $temp
}
