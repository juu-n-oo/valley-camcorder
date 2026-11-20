param([string]$ProjectRoot=(Split-Path -Parent $PSScriptRoot))
Add-Type -AssemblyName System.Speech
$voiceOutput=Join-Path $ProjectRoot "assets\audio\yunmi"
$nativeOutput=Join-Path $ProjectRoot "unity\Assets\Valley\Resources\YunmiVoice"
New-Item -ItemType Directory -Path $voiceOutput,$nativeOutput -Force | Out-Null
$yunmiSpeech=New-Object System.Speech.Synthesis.SpeechSynthesizer
$yunmiSpeech.SelectVoice("Microsoft Heami Desktop")
$yunmiLines=@{
 "exert"="하아... 조금만 더."
 "jump"="핫!"
 "hurt"="으윽!"
 "fall"="앗!"
 "recover"="휴..."
}
foreach($clipName in $yunmiLines.Keys){
 $clipPath=Join-Path $voiceOutput ($clipName+".wav")
 $yunmiSpeech.SetOutputToWaveFile($clipPath)
 $escaped=[System.Security.SecurityElement]::Escape($yunmiLines[$clipName])
 $yunmiSpeech.SpeakSsml("<speak version='1.0' xmlns='http://www.w3.org/2001/10/synthesis' xml:lang='ko-KR'><voice name='Microsoft Heami Desktop'><prosody rate='+3%' pitch='+8%'>"+$escaped+"</prosody></voice></speak>")
 $yunmiSpeech.SetOutputToNull()
 Copy-Item -LiteralPath $clipPath -Destination (Join-Path $nativeOutput ($clipName+".wav")) -Force
}
$yunmiSpeech.Dispose()
@{voice="Microsoft Heami Desktop";kind="New synthetic Korean female game voice; not a voice clone";style="Restrained teenage cartoon character; short effort and impact responses";clips=$yunmiLines} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $voiceOutput "provenance.json") -Encoding utf8
Write-Output "YUNMI_VOICE_CREATED"
