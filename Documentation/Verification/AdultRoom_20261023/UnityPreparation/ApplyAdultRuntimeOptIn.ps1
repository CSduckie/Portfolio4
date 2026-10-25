param([ValidateSet('Highlight','Chinese')] [string]$Part)
$ErrorActionPreference='Stop'
$folder='Assets/_MirrorOfLife/Scripts/Runtime/Presentation/'
$name=if($Part -eq 'Highlight'){'ChildhoodRoomHighlight.cs'}else{'ChildhoodRoomChinese.cs'}
$path=$folder+$name
$raw=[IO.File]::ReadAllText((Resolve-Path -LiteralPath $path))
$old=$raw.Replace("`r`n","`n")
$new=$old
function Replace-Once([string]$from,[string]$to) {
    if (($script:new.Split(@($from),[StringSplitOptions]::None)).Count -ne 2) { throw ('Expected one exact source fragment: '+$from) }
    $script:new=$script:new.Replace($from,$to)
}
if($Part -eq 'Highlight') {
    $sha='333e1ebc0f4ae2e4eadc128bcfad3de93708916cc2d84d441d55d418ce72a9ed'
    Replace-Once '        [Range(1f, 1.5f)] public float widthPixels = 1.25f;' @'
        [Range(1f, 1.5f)] public float widthPixels = 1.25f;
        [Tooltip("Explicit opt-in for furniture in the formal Level03 adult room.")]
        public bool includeAdultRoom;
'@
    Replace-Once @'
            get { return isActiveAndEnabled && session != null && session.State != null &&
                session.State.Age == LifeAge.Child && gameObject.scene == session.gameObject.scene &&
                gameObject.scene.name == "Level1TestScene"; }
'@ @'
            get
            {
                if (!isActiveAndEnabled || session == null || session.State == null ||
                    gameObject.scene != session.gameObject.scene) return false;
                return (session.State.Age == LifeAge.Child && gameObject.scene.name == "Level1TestScene") ||
                    (includeAdultRoom && session.State.Age == LifeAge.Adult && gameObject.scene.name == "Level03");
            }
'@
} else {
    $sha='3beb34b8091d7013af0fdcff6f3d30af92063ba05eba144940b2e9def041d08a'
    Replace-Once '        public Transform studentWorldRoot;' @'
        public Transform studentWorldRoot;
        [Header("Adult room font only (explicit opt-in)")]
        public bool includeAdultRoomFont;
        public AdultStageHud adultHud;
'@
    Replace-Once '                        (includeStudentStage && session.State.Age == LifeAge.Student));' @'
                        (includeStudentStage && session.State.Age == LifeAge.Student) ||
                        (includeAdultRoomFont && gameObject.scene.name == "Level03" &&
                            session.State.Age == LifeAge.Adult && session.State.Mode == WorldMode.Room));
'@
    Replace-Once @'
        private string TranslateCurrent(string original)
        {
'@ @'
        private string TranslateCurrent(string original)
        {
            if (includeAdultRoomFont && session != null && session.State != null && session.State.Age == LifeAge.Adult)
                return original;
'@
    Replace-Once @'
            if (includeStudentStage && studentWorldRoot != null && studentWorldRoot.gameObject.scene == session.gameObject.scene)
'@ @'
            if (includeAdultRoomFont && adultHud != null && adultHud.session == session && adultHud.gameObject.scene == session.gameObject.scene)
                uiTexts.AddRange(adultHud.GetComponentsInChildren<Text>(true));
            if (includeStudentStage && studentWorldRoot != null && studentWorldRoot.gameObject.scene == session.gameObject.scene)
'@
}
$lines=$old.Split("`n")
$arguments=@{uri=$path;precondition_sha256=$sha;strict=$true;edits=@(@{startLine=1;startCol=1;endLine=$lines.Count;endCol=$lines[-1].Length+1;newText=$new})}
$arguments | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath ($PSScriptRoot+'/'+$Part+'RuntimeEdit.args.json') -Encoding utf8
& 'Documentation/Verification/StudentTownLevel02_20261023/Invoke-Mcp.ps1' -Tool 'apply_text_edits' -ArgumentsJson ($arguments | ConvertTo-Json -Depth 10 -Compress) -ResultPath ($PSScriptRoot+'/'+$Part+'RuntimeEdit.result.json')
