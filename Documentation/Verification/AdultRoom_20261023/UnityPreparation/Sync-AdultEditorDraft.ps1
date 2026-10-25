param([Parameter(Mandatory=$true)][ValidateSet('Model','Furniture','Lighting','Verification','VisualQA')][string]$Part)
$ErrorActionPreference='Stop'
$adultDraftRoot='Documentation/Verification/AdultRoom_20261023/Pending/'
$adultEditorRoot='Assets/_MirrorOfLife/Scripts/Editor/'
$adultDraftMap=@{
 Model=@('Integration/AdultRoomModelIntegration.cs.txt','Rooms/Adult/AdultRoomModelIntegration.cs')
 Furniture=@('Furniture/AdultRoomFurnitureIntegration.cs.txt','Rooms/Adult/AdultRoomFurnitureIntegration.cs')
 Lighting=@('Integration/AdultRoomLighting.cs.txt','Rooms/Adult/AdultRoomLighting.cs')
 Verification=@('Verification/AdultRoomTemplateVerification.cs.txt','Verification/AdultRoomTemplateVerification.cs')
 VisualQA=@('Verification/AdultRoomTemplateVisualQA.cs.txt','Verification/AdultRoomVisualQA.cs')
}
$adultDraftPath=$adultDraftRoot+$adultDraftMap[$Part][0]
$adultTargetPath=$adultEditorRoot+$adultDraftMap[$Part][1]
$adultNewText=[IO.File]::ReadAllText((Resolve-Path -LiteralPath $adultDraftPath))
if(Test-Path -LiteralPath $adultTargetPath){
 $adultOldText=[IO.File]::ReadAllText((Resolve-Path -LiteralPath $adultTargetPath))
 if($adultOldText.Replace("`r`n","`n") -eq $adultNewText.Replace("`r`n","`n")){Write-Output 'Already matches reviewed draft'; exit 0}
 $adultOldLines=$adultOldText.Split("`n")
 $adultEditStart=1
 if($Part -eq 'VisualQA'){
  $adultUsingOld=[regex]::Match($adultOldText,'(?m)^using System;')
  $adultUsingNew=[regex]::Match($adultNewText,'(?m)^using System;')
  if(!$adultUsingOld.Success -or !$adultUsingNew.Success){throw 'Expected using anchor missing'}
  $adultEditStart=($adultOldText.Substring(0,$adultUsingOld.Index).Split("`n")).Count
  $adultNewText=$adultNewText.Substring($adultUsingNew.Index)
 }
 $adultTool='apply_text_edits'
 $adultArgs=@{uri=$adultTargetPath;precondition_sha256=(Get-FileHash -LiteralPath $adultTargetPath -Algorithm SHA256).Hash.ToLowerInvariant();strict=$true;edits=@(@{startLine=$adultEditStart;startCol=1;endLine=$adultOldLines.Count;endCol=$adultOldLines[-1].Length+1;newText=$adultNewText})}
}else{
 $adultTool='create_script'
 $adultArgs=@{path=$adultTargetPath;contents=$adultNewText}
}
$adultResponse=& 'Documentation/Verification/StudentTownLevel02_20261023/Invoke-Mcp.ps1' -Tool $adultTool -ArgumentsJson ($adultArgs|ConvertTo-Json -Depth 15 -Compress) -ResultPath ($PSScriptRoot+'/SyncTemplate'+$Part+'.json')
$adultParsed=$adultResponse|ConvertFrom-Json
[pscustomobject]@{part=$Part;success=$adultParsed.success;message=$adultParsed.message;sha256=$adultParsed.data.sha256}|ConvertTo-Json -Compress
