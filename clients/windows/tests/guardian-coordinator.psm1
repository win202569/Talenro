#requires -Version 7.0
# No imports, environment mutation, native defaults or work at module load.
function Invoke-GuardianCoordinator {
    [CmdletBinding()]
    param([hashtable]$Ports,[hashtable]$Policy)
    $result=[ordered]@{Status='NotStarted';RunId=$null;LaunchAttempted=$false;PromptsAllowed=$false;OriginalExitVerified=$false;Finalized=$false;ScheduledCoverage='Failed';ErrorCode='MissingPorts'}
    $required=@('Preflight','StartGuardian','AwaitReady','CaptureOrigin','LaunchTarget','AssignTarget','AwaitBound','ObserveOriginalExit','PostRunHashes','FinalizeEvidence','CancelPhone','WaitNext')
    if($Ports.Count -ne $required.Count){return [pscustomobject]$result}
    foreach($name in $required){if($name -cnotin $Ports.Keys -or $Ports[$name] -isnot [scriptblock]){return [pscustomobject]$result}}
    $state=@{Last=[long]-1;Cap=[long]10001;Original=$null;Control=$null;Issuer=$null}
    function Clock([int]$wait=0){
        if($wait -lt 0 -or $wait -gt 2000){throw 'WaitRejected'}
        $n=& $Ports.WaitNext $wait
        if($n -isnot [long] -or $n -lt 0 -or $n -lt $state.Last){throw 'ClockRejected'}
        $state.Last=$n
        return $n
    }
    function Await($pending){
        if($pending -isnot [Threading.Tasks.Task]){throw 'AsyncPortRequired'}
        while(-not $pending.IsCompleted){if((Clock 2000) -ge $state.Cap){throw 'Deadline'}}
        if((Clock) -ge $state.Cap){throw 'Deadline'}
        return $pending.GetAwaiter().GetResult()
    }
    try {
        $result.Status='Rejected';$result.ErrorCode='PreflightRejected'
        if($Policy.RunId -isnot [guid] -or $Policy.RunId -eq [guid]::Empty -or $Policy.Digest -cnotmatch '^[0-9a-f]{64}$'){return [pscustomobject]$result}
        $result.RunId=$Policy.RunId
        $facts=& $Ports.Preflight $Policy
        # These are raw readings from the trusted injected preflight, NOT Verified flags.
        if($facts.Elevated -isnot [bool] -or $facts.Elevated -or $facts.UserSid -cne $Policy.UserSid -or
            $facts.SessionId -ne $Policy.SessionId -or $facts.TargetCount -ne 0 -or
            $facts.SourceHash -cne $Policy.SourceHash -or $facts.LauncherHash -cne $Policy.LauncherHash -or
            $facts.Artifacts.Count -ne 6 -or $Policy.Artifacts.Count -ne 6){return [pscustomobject]$result}
        foreach($name in $Policy.Artifacts.Keys){if($Policy.Artifacts[$name] -cnotmatch '^[0-9a-f]{64}$' -or $facts.Artifacts[$name] -cne $Policy.Artifacts[$name]){return [pscustomobject]$result}}
        if($facts.Paths.Count -ne $Policy.Paths.Count -or $facts.Paths.Count -eq 0){return [pscustomobject]$result}
        for($i=0;$i -lt $Policy.Paths.Count;$i++){if($facts.Paths[$i].Reparse -isnot [bool] -or $facts.Paths[$i].Reparse -or -not [string]::Equals($facts.Paths[$i].FullPath,$Policy.Paths[$i],[StringComparison]::OrdinalIgnoreCase)){return [pscustomobject]$result}}
        $guardian=& $Ports.StartGuardian $Policy
        $state.Control=$guardian.Control
        if($null -eq $state.Control -or $state.Control.GetType().FullName -cne 'Talenro.Observation.CloseGuardian.GuardianControlSession'){throw 'ControlRequired'}
        $ready=Await (& $Ports.AwaitReady $guardian)
        $readyResult=$state.Control.Receive($ready,(Clock))
        if($readyResult.Status.ToString() -cne 'Success' -or -not $state.Control.ClaimLaunch()){throw 'ReadyRejected'}
        $origin=& $Ports.CaptureOrigin
        if($origin.Ticks -isnot [long] -or $origin.Ticks -le 0 -or $origin.Frequency -isnot [long] -or $origin.Frequency -le 0){throw 'OriginRejected'}
        # This latch precedes the only launch call, including a thrown/unknown launch.
        $result.LaunchAttempted=$true
        $launch=& $Ports.LaunchTarget $Policy $origin
        $state.Original=$launch.Original
        $state.Issuer=$launch.ExitObserver
        if($null -eq $state.Original -or $null -eq $state.Issuer -or $launch.AcquiredMs -isnot [long] -or $launch.AcquiredMs -lt 0 -or $launch.AcquiredMs -gt 10000){throw 'LaunchEvidenceRejected'}
        $state.Last=$launch.AcquiredMs
        $assigned=Await (& $Ports.AssignTarget $guardian $launch $origin $state.Control)
        if(-not $assigned.FullFrame -or $assigned.CompletedMs -gt (Clock) -or $assigned.CompletedMs -gt 10000 -or
            $state.Control.Sent($assigned.Frame,$assigned.CompletedMs).Status.ToString() -cne 'Success'){throw 'AssignmentRejected'}
        foreach($sequence in 2,3){
            $ack=Await (& $Ports.AwaitBound $sequence)
            if($state.Control.Receive($ack,(Clock)).Status.ToString() -cne 'Success'){throw 'BoundRejected'}
        }
        if(-not $state.Control.PromptsAllowed){throw 'BoundRequired'}
        $result.PromptsAllowed=$true;$state.Cap=[long]360000;$result.Status='Unknown';$result.ErrorCode='ExitUnproved'
        $exit=Await (& $Ports.ObserveOriginalExit $state.Issuer $state.Original)
        if($null -eq $exit.Value -or -not $state.Issuer.Owns($exit.Value)){throw 'OriginalExitRejected'}
        $result.OriginalExitVerified=$true
        $hashes=& $Ports.PostRunHashes
        foreach($name in $Policy.Artifacts.Keys){if($hashes[$name] -cne $Policy.Artifacts[$name]){throw 'PostHashRejected'}}
        # A separate evidence correlator is required. Missing/boolean-only output
        # never turns the local exit proof into full guarded-close acceptance.
        $final=& $Ports.FinalizeEvidence $exit.Value $state.Issuer
        if($null -eq $final -or $final.GetType().FullName -cne 'Talenro.Observation.CloseGuardian.CoordinatorFinalProof' -or
            -not $state.Issuer.OwnsFinal($final) -or (Clock) -ge 360000){throw 'FinalizationUnproved'}
        $result.Finalized=$true;$result.Status='Completed';$result.ScheduledCoverage=$final.Verdict.ToString();$result.ErrorCode=''
    }
    catch{$result.ErrorCode='CoordinatorEvidenceRejected';if($result.LaunchAttempted){$result.Status='Unknown'}}
    finally{& $Ports.CancelPhone | Out-Null;$result.PromptsAllowed=$false}
    [pscustomobject]$result
}
Export-ModuleMember -Function Invoke-GuardianCoordinator
