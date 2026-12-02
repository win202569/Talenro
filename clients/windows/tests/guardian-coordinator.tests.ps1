#requires -Version 7.0
$ErrorActionPreference='Stop'
$script:calls=0
function global:Start-Process { $script:calls++; throw 'Forbidden real launch' }
function global:Stop-Process { $script:calls++; throw 'Forbidden termination' }
function global:Get-CimInstance { $script:calls++; throw 'Forbidden native query' }
function global:dotnet { $script:calls++; throw 'Forbidden build' }
Import-Module (Join-Path $PSScriptRoot 'guardian-coordinator.psm1') -Force
$count=0
function Check($value,$name){if(-not $value){throw "Failed: $name"};$script:count++}
Check ($script:calls -eq 0) 'inert import'
$result=Invoke-GuardianCoordinator -Ports @{} -Policy @{}
Check ($result.Status -eq 'NotStarted') 'missing ports do not start'
Check (-not $result.LaunchAttempted) 'missing ports no launch'
Check (-not $result.OriginalExitVerified) 'no implicit exit proof'
Check ($script:calls -eq 0) 'no real calls'
Add-Type -Path (Join-Path $PSScriptRoot '../Talenro.Demo.Tests/bin/Debug/net10.0/Talenro.Demo.Tests.dll')
foreach($fault in @('none','ready-late','bound-late','hash','missing-exit','exit-late','flags-only')){
    $h=[Talenro.Demo.Tests.GuardianCoordinatorHarness]::new()
    $counts=@{Launch=0;Cancel=0;Origin=0}
    $hashes=@{};1..6|ForEach-Object{$hashes["artifact$_"]='2'*64}
    $policy=@{RunId=$h.Frame.Policy.RunId;Digest=$h.Frame.Policy.Digest;UserSid='S-1-5-21-test';SessionId=1;SourceHash=('5'*64);LauncherHash=('6'*64);Artifacts=$hashes;Paths=@('C:\candidate')}
    $ports=@{
        Preflight={param($p) [pscustomobject]@{Elevated=$false;UserSid=$p.UserSid;SessionId=1;TargetCount=0;SourceHash=$p.SourceHash;LauncherHash=$p.LauncherHash;Artifacts=$hashes;Paths=@([pscustomobject]@{FullPath='C:\candidate';Reparse=$false})}}.GetNewClosure()
        StartGuardian={param($p) [pscustomobject]@{Control=$h.Control}}.GetNewClosure()
        AwaitReady={param($g) if($fault -eq 'ready-late'){$h.Now=10001};$h.Ready()}.GetNewClosure()
        CaptureOrigin={$counts.Origin++;[pscustomobject]@{Ticks=[long]1000;Frequency=[long]10000000}}.GetNewClosure()
        LaunchTarget={param($p,$o) $counts.Launch++;$h.Now=500;[pscustomobject]@{Original=$h.Original;ExitObserver=$h.ExitObserver;AcquiredMs=[long]500}}.GetNewClosure()
        AssignTarget={param($g,$l,$o,$c) $h.Assign()}.GetNewClosure()
        AwaitBound={param($s) if($fault -eq 'bound-late'){$h.Now=10001};$h.Bound($s)}.GetNewClosure()
        ObserveOriginalExit={param($i,$o) $h.Now=if($fault -eq 'exit-late'){360000}else{359000};if($fault -eq 'missing-exit'){return [Threading.Tasks.Task]::FromResult([object]@{Value=$null})};$h.Exit()}.GetNewClosure()
        PostRunHashes={if($fault -eq 'hash'){return @{bad='x'}};$hashes}.GetNewClosure()
        FinalizeEvidence={param($e,$i) if($fault -eq 'flags-only'){return @{Finalized=$true;Passed=$true}};$h.Finish($e)}.GetNewClosure()
        CancelPhone={$counts.Cancel++}.GetNewClosure()
        WaitNext={param($ms) if($ms -gt 2000){throw 'Oversized wait'};[long]$h.Now}.GetNewClosure()
    }
    $r=Invoke-GuardianCoordinator -Ports $ports -Policy $policy
    Check ($counts.Launch -le 1) "$fault launch at most once"
    Check ($counts.Cancel -eq 1) "$fault cancels phone"
    if($fault -eq 'none'){
        Check ($r.Status -eq 'Completed') 'complete correlated original exit'
        Check ($r.ScheduledCoverage -eq 'NotExercised') 'early exit is not scheduled coverage'
        Check ($counts.Origin -eq 1) 'immutable origin captured once'
    }else{Check (-not $r.Finalized) "$fault cannot finalize"}
    if($fault -eq 'ready-late'){Check ($counts.Launch -eq 0) 'no launch after late ready'}
}
Check ($script:calls -eq 0) 'all cases no real calls'
"Passed: $count; Failed: 0; Real calls: $script:calls"
