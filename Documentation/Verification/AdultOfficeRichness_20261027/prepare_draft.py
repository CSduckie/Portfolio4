from pathlib import Path
import json, re, hashlib

out = Path('Documentation/Verification/AdultOfficeRichness_20261027')
src = Path('Assets/_MirrorOfLife/Scripts/Editor/AdultOfficeLifeDetailBuilder.cs').read_text(encoding='utf-8-sig')
src = src.replace('AdultOfficeLifeDetailBuilder', 'AdultOfficeRichnessBuilder')
src = src.replace('12_OfficeLifeDetails', '13_OfficeRichness')
src = src.replace('AdultOfficeSynty2D/LifeDetails', 'AdultOfficeSynty2D/Richness')
src = src.replace('OfficeSynty/LifeDetails', 'OfficeSynty/Richness')
src = src.replace('AdultOfficeHingedDoors_20261027/Build/OfficeLifeDetailsAudit.json', 'AdultOfficeRichness_20261027/Build/OfficeRichnessAudit.json')
src = src.replace('PF_OfficeLife_', 'PF_OfficeRichness_').replace('PF_OfficeLifeDetails_All', 'PF_OfficeRichness_All')
src = src.replace('Life_', 'Richness_').replace('PF_Life_', 'PF_Richness_').replace('M_Life_', 'M_Richness_')
sources = [
    'SM_Prop_CubicalWall_01', 'SM_Prop_CubicalWall_01_Half', 'SM_Prop_CubicalWall_Pillar_01',
    'SM_Prop_Desk_04', 'SM_Prop_Computer_Setup_02', 'SM_Prop_Chair_03',
    'SM_Prop_Paper_Pile_03', 'SM_Prop_FolderTray_01', 'SM_Prop_Folder_Holder_02',
    'SM_Prop_Cup_Pens_01', 'SM_Prop_Cup_Red_01', 'SM_Prop_Cup_Boss_01',
    'SM_Prop_Stapler_01', 'SM_Prop_Coffee_Tray_01_Full', 'SM_Prop_Plant_08',
    'SM_Prop_Poster_Stocks_01', 'SM_Prop_Poster_01', 'SM_Prop_Poster_03', 'SM_Prop_CorkBoard_03',
    'SM_Bld_FeatureWall_Wood_01', 'SM_Prop_Kitchen_Counter_01', 'SM_Prop_Kitchen_Cabinet_01',
    'SM_Prop_CoffeeMachine_Dripper_01', 'SM_Prop_Cup_01', 'SM_Prop_Cabinets_02',
    'SM_Prop_PaperTray_01_Full_01', 'SM_Prop_Shelf_Wall_03', 'SM_Prop_Book_Group_05',
    'SM_Prop_Folder_PVC_01', 'SM_Prop_PaperShredder_01', 'SM_Prop_Sign_Kitchen_01'
]
src = re.sub(r'static readonly string\[\] Sources = \{.*?\n        \};', 'static readonly string[] Sources = {\n            '+',\n            '.join('"'+n+'"' for n in sources)+'\n        };', src, flags=re.S)
src = src.replace('Need(owner.Find("11_OfficeDetails"), "The existing 211 office details must be present.");', 'Need(owner.Find("11_OfficeDetails") && owner.Find("12_OfficeLifeDetails"), "Both accepted office-detail layers must be present.");')
src = src.replace('Transform g = Group(zone, root); LightTouch(zone, owner.Find(zone), g);\n                    if (zone == "01_Reception") Reception(g);\n                    if (zone == "04_Records") EquipmentWall(g);\n                    if (zone == "05_Connection") CopyCorner(g);\n                    if (zone == "07_UpperRecords") UpperArchive(g);\n                    if (zone == "08_Atrium") Atrium(g);', '''Transform g = Group(zone, root);
                    DressExisting(zone, owner.Find(zone), g);
                    if (zone == "02_Meeting") { MeetingGraphics(g); CoffeePoint(g, 202.55f, "01_UpperRoute/Upper_Base_Left"); }
                    if (zone == "03_Workstations") {
                        Cubicle(g, 222.30f, "01_UpperRoute/Upper_Base_Left", 0);
                        Cubicle(g, 232.45f, "01_UpperRoute/Upper_Base_Right", 1);
                    }
                    if (zone == "04_Records") FilingPoint(g, 239.05f, "01_UpperRoute/Upper_Base_Right");
                    if (zone == "06_Manager") Cubicle(g, 260.20f, "02_LowerRoute/Lower_StartGround", 1);
                    if (zone == "07_UpperRecords") Cubicle(g, 279.95f, "02_LowerRoute/Lower_BossPlateau", 0);
                    if (zone == "09_Departure") FilingPoint(g, 327.00f, "02_LowerRoute/ArrivalFloor");''')
src = src.replace('Need(sequence >= 45 && sequence <= 110,', 'Need(sequence >= 65 && sequence <= 200,')
src = src.replace('Added " + sequence + " source-asset office details; copy/filing/waiting corners use actual route support heights. Existing 211 details unchanged.', 'Added " + sequence + " source-asset office richness props. Existing 211 + 73 details unchanged.')
begin = src.index('        static void LightTouch(')
end = src.index('        static Renderer Put(', begin)
src = src[:begin] + (out / 'LayoutMethods.cs.txt').read_text(encoding='utf-8') + '\n' + src[end:]
src = src.replace('result.SetFloat("_Haze", .045f)', 'result.SetFloat("_Haze", .025f)')
src = src.replace('"L" + (++sequence)', '"R" + (++sequence)')
src = src.replace('foreach (Bounds k in keepouts) Need', 'foreach (Bounds k in keepouts) Need')
src = src.replace('static void ValidateNew()\n        {', '''static void ValidateNew()
        {
            // New geometry must not intersect older furniture in 3D. Projected overlap
            // at a different depth is the intended layered composition.
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true)) {
                foreach (var old in owner.GetComponentsInChildren<MeshRenderer>(false)) {
                    if (!old.enabled || old.transform.IsChildOf(root)) continue;
                    // Floors/walls are existing support. Exact support contact has .004-.008 clearance.
                    Bounds a = r.bounds, b = old.bounds; a.Expand(-.012f); b.Expand(-.012f);
                    Need(!a.Intersects(b), "New detail intersects existing art: " + r.name + " vs " + PathOf(old.transform));
                }
            }''')
# Add direct mounted graph and cubicle support checks; leave the existing staging/snapshot machinery.
draft = out / 'AdultOfficeRichnessBuilder.cs.txt'
draft.write_text(src, encoding='utf-8')
catalog = json.loads(Path('Documentation/Verification/AdultOfficeSynty_20261027/OfficeAssetCatalog.json').read_text(encoding='utf-8-sig'))
byname = {x['name']:x for x in catalog}
missing = [n for n in sources if n not in byname]
assert not missing, missing
for n in sources:
    assert Path(byname[n]['path']).exists(), byname[n]['path']
(out/'SourceAssets.json').write_text(json.dumps([byname[n] for n in sources], ensure_ascii=False, indent=2),encoding='utf-8')
(out/'Draft_SHA256.txt').write_text(hashlib.sha256(draft.read_bytes()).hexdigest()+'\n',encoding='utf-8')
print('Draft ready:',len(src.splitlines()),'lines;',len(sources),'verified source prefabs;',hashlib.sha256(draft.read_bytes()).hexdigest())
