import pathlib,json,struct,csv,html,zipfile,hashlib
ROOT=pathlib.Path('E:/Portfolio4');OUT=ROOT/'Captures/Props_640_20261109';QA=ROOT/'Documentation/Verification/PropScreenshots_20261109'
data=json.loads((OUT/'manifest.json').read_text(encoding='utf-8'));items=data['items'];checks=[]
for row in items:
 p=ROOT/row['output'];raw=p.read_bytes();assert raw[:8]==b'\x89PNG\r\n\x1a\n';width,height=struct.unpack('>II',raw[16:24]);assert (width,height)==(640,640)
 checks.append({'path':row['output'],'width':width,'height':height,'bytes':len(raw),'sha256':hashlib.sha256(raw).hexdigest()})
assert len(items)==26 and len(list(OUT.glob('Level*/*.png')))==26
(QA/'Image_QA.json').write_text(json.dumps({'passed':True,'count':26,'resolution':[640,640],'images':checks},indent=2),encoding='utf-8')
with (OUT/'道具清单.csv').open('w',encoding='utf-8-sig',newline='') as f:
 w=csv.writer(f);w.writerow(['关卡','道具名称','道具ID','图片','Unity场景','对象路径'])
 for r in items:w.writerow([r['level'],r['name'],r['id'],str((ROOT/r['output']).relative_to(OUT)).replace('\\','/'),r['scene'],r['path']])
parts=['<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>游戏道具 · 640×640</title><style>body{margin:0;background:#f5f5f3;color:#252b31;font:16px "Microsoft YaHei",sans-serif}main{max-width:1260px;margin:40px auto;padding:0 24px}h1{font-size:30px;margin-bottom:8px}p{color:#606b76}h2{margin-top:42px;font-size:22px}.grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(240px,1fr));gap:18px}.card{background:white;border:1px solid #ddd;border-radius:12px;overflow:hidden}.card img{width:100%;display:block}.caption{padding:12px 16px}.caption strong{display:block}.caption small{color:#64707d;word-break:break-all}a{color:inherit;text-decoration:none}</style><main><h1>游戏道具截图</h1><p>26 件可拾取、背包与任务道具 · 每张 640 × 640 PNG · Unity 项目实际模型截图</p>']
for level,title in [('Level01','第一关 · 儿童'),('Level02','第二关 · 学生'),('Level03','第三关 · 中年'),('Level04','第四关 · 老年')]:
 parts.append('<h2>'+title+'</h2><div class="grid">')
 for r in items:
  if r['level']!=level:continue
  rel=(ROOT/r['output']).relative_to(OUT).as_posix();parts.append('<a class="card" href="'+html.escape(rel)+'"><img loading="lazy" src="'+html.escape(rel)+'"><div class="caption"><strong>'+html.escape(r['name'])+'</strong><small>'+html.escape(r['id'])+' · 640×640</small></div></a>')
 parts.append('</div>')
parts.append('</main></html>');(OUT/'index.html').write_text(''.join(parts),encoding='utf-8')
(OUT/'说明.txt').write_text('游戏道具截图\n\n通过 Portfolio4 本地 Unity MCP 从当前四个 WallProjection 正式串联关卡采集。\n范围：仅可拾取、背包和任务道具，共26张；包括可搬运积木、三份书堆、投影笔记本、批注书和拐杖。\n每张PNG严格640×640，浅灰背景、独立物品构图。按关卡保留不同外观和物理实例。\n打开 index.html 可浏览全部图片；道具清单.csv 和 manifest.json 可追溯对应场景与物体路径。\n不包含普通家具、装饰品、NPC和废弃隐藏测试物。原Unity场景及模型未保存更改。\n',encoding='utf-8')
archive=OUT.parent/'Props_640_20261109.zip'
with zipfile.ZipFile(archive,'w',zipfile.ZIP_DEFLATED) as z:
 for p in sorted(OUT.rglob('*')):
  if p.is_file():z.write(p,p.relative_to(OUT.parent).as_posix())
print(json.dumps({'count':26,'archive':str(archive),'archiveBytes':archive.stat().st_size,'gallery':str(OUT/'index.html')},ensure_ascii=False))
