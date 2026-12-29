# Measure just this Windows player. Adapter IDs, command lines, other games
# and the user's directory are never included in the measurements.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][System.Diagnostics.Process]$Player,
    [Parameter(Mandatory)][string]$Destination,
    [ValidateRange(500,15000)][int]$IntervalMs=2500
)
$ErrorActionPreference='Stop'
$watch=[System.Diagnostics.Stopwatch]::StartNew()
if($Player.HasExited){return}
$metrics=@()
$series=[Collections.Generic.List[string]]::new()
$series.Add('elapsedMs,adapter,dedicatedBytes,sharedBytes,commitBytes,workingSetBytes,readMicroseconds')
try {
    $category=[System.Diagnostics.PerformanceCounterCategory]::new('GPU Process Memory')
    $keys=@('Dedicated Usage','Shared Usage','Total Committed')
    $prefix="pid_$($Player.Id)_"
    $attached=@{}
    while(!$Player.WaitForExit($IntervalMs)){
        if($metrics.Count -eq 0 -or $watch.ElapsedMilliseconds -lt 15000){
            foreach($instance in $category.GetInstanceNames()){
                if(!$instance.StartsWith($prefix) -or $attached.ContainsKey($instance)){continue}
                $attached.Add($instance,$attached.Count)
                foreach($key in $keys){
                    $metrics+=[System.Diagnostics.PerformanceCounter]::new('GPU Process Memory',$key,$instance,$true)
                }
            }
        }
        $elapsed=$watch.ElapsedMilliseconds
        $Player.Refresh()
        if($Player.HasExited){break}
        $ram=$Player.WorkingSet64
        for($j=0;$j -lt $metrics.Count;$j+=3){
            $t=$watch.ElapsedTicks
            try{
                $dedicated=$metrics[$j].RawValue
                $shared=$metrics[$j+1].RawValue
                $commit=$metrics[$j+2].RawValue
            }catch{continue}
            $cost=[int](1000000*($watch.ElapsedTicks-$t)/[Diagnostics.Stopwatch]::Frequency)
            $series.Add("$elapsed,$($j/3),$dedicated,$shared,$commit,$ram,$cost")
        }
    }
}catch{
    Write-Warning ('GPU counter unavailable. '+$_.Exception.Message)
}finally{
    foreach($counter in $metrics){$counter.Dispose()}
    if(!$Player.HasExited){$Player.WaitForExit()}
    [IO.File]::WriteAllLines($Destination,$series,[Text.UTF8Encoding]::new($false))
}
