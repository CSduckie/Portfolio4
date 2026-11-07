from pathlib import Path
P=Path(__file__).resolve().parent
code=(P/'Unity_Integrate_Dressing.cs.txt').read_text(encoding='utf-8')
code=code.replace('need(!System.IO.Directory.Exists(art),"New art folder already exists; review before retry");','need(System.IO.Directory.Exists(art),"Prepared patch assets required");')
start=code.index('System.IO.Directory.CreateDirectory(doc+"/Backup");')
end=code.index('var prefabScene=',start)
code=code[:start]+'''var savedBefore=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(doc+"/Level03_Protected_Before.json"));
var currentBefore=new Newtonsoft.Json.Linq.JObject();foreach(var r in originals)currentBefore[stable(r.Key)]=r.Value;
need(Newtonsoft.Json.Linq.JToken.DeepEquals(savedBefore,currentBefore),"Scene changed since original protected snapshot; do not retry blindly");
System.Func<string,string> hash=p=>{using(var h=System.Security.Cryptography.SHA256.Create())return System.BitConverter.ToString(h.ComputeHash(System.IO.File.ReadAllBytes(p))).Replace("-","").ToLowerInvariant();};
var files=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(doc+"/Files_Before.json"));
foreach(var f in files.Properties())need(System.IO.File.Exists(f.Name)&&hash(f.Name)==(string)f.Value,"Protected original asset changed");
var mats=new System.Collections.Generic.Dictionary<string,UnityEngine.Material>();int reused=0,created=0;
foreach(var row in plan["materials"]){string name=(string)row["name"];UnityEngine.Material m=null;foreach(var dir in new[]{"Assets/_MirrorOfLife/Art/AdultRoom/OfficeRevision_20261028/Materials","Assets/_MirrorOfLife/Art/AdultRoom/Materials",art+"/Materials"}){m=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(dir+"/"+name+".mat");if(m!=null)break;}need(m!=null,"Prepared material missing");mats[name]=m;if(UnityEditor.AssetDatabase.GetAssetPath(m).StartsWith(art+"/",System.StringComparison.Ordinal))created++;else reused++;}
string modelPath=art+"/Models/AdultRoom_Dressing_20261029.fbx";need(hash(modelPath)==hash(source+"/"+(string)plan["model"]),"Prepared FBX differs from source");
var materialContract=Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(source+"/Material_Geometry_Contract.json"));
var materialEvidence=new Newtonsoft.Json.Linq.JArray();
''' + code[end:]
start=code.index('  var names=System.Linq.')
end=code.index('r.renderingLayerMask|=4u;',start)
code=code[:start]+'''  // FBX import may reorder/prune material slots along with submesh indices.
  // Validate real triangle geometry per named material; never force source slot order.
  var expected=materialContract[(string)row["exportPath"]] as Newtonsoft.Json.Linq.JObject;
  var areas=new System.Collections.Generic.Dictionary<string,float>();var boxes=new System.Collections.Generic.Dictionary<string,UnityEngine.Bounds>();
  need(f.sharedMesh.subMeshCount==r.sharedMaterials.Length,"Submesh/material binding count mismatch");
  for(int sm=0;sm<f.sharedMesh.subMeshCount;sm++){var mat=r.sharedMaterials[sm];need(mat!=null&&mats.ContainsKey(mat.name)&&mat==mats[mat.name],"Imported material reference invalid");var ix=f.sharedMesh.GetTriangles(sm);if(!areas.ContainsKey(mat.name))areas[mat.name]=0;
   foreach(int vi in ix){var wp=t.TransformPoint(vs[vi]);UnityEngine.Bounds bb;if(!boxes.TryGetValue(mat.name,out bb))bb=new UnityEngine.Bounds(wp,UnityEngine.Vector3.zero);else bb.Encapsulate(wp);boxes[mat.name]=bb;}
   for(int j=0;j<ix.Length;j+=3){var a=t.TransformPoint(vs[ix[j]]);var b1=t.TransformPoint(vs[ix[j+1]]);var c1=t.TransformPoint(vs[ix[j+2]]);areas[mat.name]+=UnityEngine.Vector3.Cross(b1-a,c1-a).magnitude*.5f;}
  }
  need(areas.Count==expected.Count,"Used material set mismatch");
  foreach(var spec in expected.Properties()){need(areas.ContainsKey(spec.Name),"Expected material unused: "+spec.Name);float ar=(float)spec.Value["area"];float delta=UnityEngine.Mathf.Abs(areas[spec.Name]-ar);need(delta<UnityEngine.Mathf.Max(.000001f,ar*.005f),"Material triangle area mismatch: "+t.name+"/"+spec.Name);var mn=spec.Value["minimumUnity"];var mx=spec.Value["maximumUnity"];var bb=boxes[spec.Name];float err=UnityEngine.Mathf.Max((bb.min-new UnityEngine.Vector3((float)mn[0],(float)mn[1],(float)mn[2])).magnitude,(bb.max-new UnityEngine.Vector3((float)mx[0],(float)mx[1],(float)mx[2])).magnitude);need(err<.003f,"Per-material geometry bounds mismatch");materialEvidence.Add(new Newtonsoft.Json.Linq.JObject{["object"]=t.name,["material"]=spec.Name,["areaError"]=delta,["boundsError"]=err});}
  '''+code[end:]
code=code.replace('System.IO.File.WriteAllText(doc+"/Integration_Receipt.json",receipt.ToString());','System.IO.File.WriteAllText(doc+"/Material_Geometry_Verification.json",materialEvidence.ToString());System.IO.File.WriteAllText(doc+"/Integration_Receipt.json",receipt.ToString());')
(P/'Unity_Resume_Dressing.cs.txt').write_text(code,encoding='utf-8')
print('Prepared reviewed resume body:',len(code))
