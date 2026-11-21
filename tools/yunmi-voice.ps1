param(
 [string]$ProjectRoot=(Split-Path -Parent $PSScriptRoot),
 [string]$ModelDir="",
 [string]$Deps="",
 [string]$Python="python",
 [string]$Voice="F3"
)
$ErrorActionPreference="Stop"
if(!$ModelDir){$ModelDir=Join-Path $ProjectRoot "tmp\yunmi-art-review\tts-model"}
if(!$Deps){$Deps=Join-Path $ProjectRoot "tmp\yunmi-art-review\tts-deps"}
if(!(Test-Path -LiteralPath (Join-Path $ModelDir "onnx\tts.json"))){
 throw "Pass -ModelDir pointing to the Supertonic 3 ONNX model and voice_styles. See tools/yunmi-voice.py."
}
& $Python (Join-Path $ProjectRoot "tools\yunmi-voice.py") --model-dir $ModelDir --deps $Deps --voice $Voice
if($LASTEXITCODE -ne 0){throw "Yunmi neural voice generation failed ($LASTEXITCODE)."}
