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
    [void](Invoke-Wec 0 @('check', $samplePath))
    [void](Invoke-Wec 0 @('check', $mainPath))
    foreach ($presence in @('present', 'gone', 'unknown')) {
        $arguments = @('run', '--detailed-full', $samplePath)
        if ($presence -ne 'unknown') { $arguments += @('--input', "you.presence=$presence") }
        $sample = Invoke-Wec 0 $arguments | ConvertFrom-Json
        Assert-World ($sample.state.'i.current' -eq 'DC') 'The switch did not update i.current.'
        Assert-World ($sample.truths -notcontains 'you has warmth') 'Shared warmth outlived its rule.'
        Assert-World ($sample.truths -notcontains 'you has circumference') 'The rehearsal gift escaped.'
        Assert-World ($sample.rehearsals[1].truths -contains 'you has circumference') 'Missing local rehearsal gift.'
        Assert-World (($sample.truths -contains 'you has light') -eq ($presence -eq 'present')) 'Live gift ignored presence.'
        Assert-World (($sample.truths -contains 'i has light') -eq ($presence -ne 'present')) 'Give did not move light.'
        $expectedPresence = if ($presence -ne 'unknown') { $presence } else { $null }
        Assert-World ($sample.state.'you.presence' -eq $expectedPresence) 'Rehearsal changed the live input.'
    }

    $main = Invoke-Wec 0 @('run', '--detailed', $mainPath, '--input', 'you.presence=gone', '--input', 'you.departure=witnessed') | ConvertFrom-Json
    Assert-World ($main.state.'object.state' -eq 'uninitialized') 'The absent visitor supplied pieces.'
    Assert-World ($main.truths -contains 'me is isolated') 'Departure did not support isolation.'
    Assert-World (@($main.events | Where-Object name -eq 'refrain').Count -eq 5) 'Departure refrain count changed.'
    Assert-World (@($main.events | Where-Object name -eq 'execution').Count -eq 14) 'Execution refrain count changed.'
    $main = Invoke-Wec 0 @('run', '--detailed', $mainPath, '--input', 'you.presence=present') | ConvertFrom-Json
    Assert-World ($main.state.'object.state' -eq 'initialized') 'The present visitor could not initialize the object.'
    Assert-World ($main.truths -notcontains 'you has pieces') 'Initialization did not move the pieces.'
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
switch i.current from AC to DC
when i is radiant:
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

    Write-Output 'World compiler regression tests passed.'
} finally {
    Remove-Item -LiteralPath @($file, $stderr) -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $temp
}
