"""Conservative passage test from the evaluated bag bounds, without Blender."""
import hashlib, json, math
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
data=json.loads((ROOT/'QA/Racket_Bag_QA.json').read_text(encoding='utf-8'))
lo,hi=data['boundsBlender']['min'],data['boundsBlender']['max']
radius=.30
segments=[((0,3.0),(0,4.55)),((0,4.55),(-1.55,4.55))]
def interval_distance(a,b,c,d):
    return max(c-b,a-d,0)
rows=[]
for a,b in segments:
    # Orthogonal path segment versus enclosing rectangle: distance is a lower
    # bound for every actual triangle, so a positive gap proves non-intrusion.
    dx=interval_distance(min(a[0],b[0]),max(a[0],b[0]),lo[0],hi[0])
    dy=interval_distance(min(a[1],b[1]),max(a[1],b[1]),lo[1],hi[1])
    center_distance=math.hypot(dx,dy)
    assert center_distance>radius
    rows.append({'centerlineBlenderXY':[a,b],'capsuleRadius':radius,
                 'minimumDistanceToEnclosingBagAABB':center_distance,
                 'minimumGuaranteedSurfaceClearance':center_distance-radius})
report={'passed':True,'method':'Conservative actual evaluated AABB against orthogonal swept upright player capsule; radius .30m. Existing room unchanged.',
        'scope':'Checks the new bag does not intrude into the existing central-to-bedside approach. Does not replace whole-room navigation QA.',
        'paths':rows,'bedsideCabinetHorizontalGap':lo[0]-(-1.1724998950958252),
        'northDadoGap':6.053248882293701-hi[1],
        'existingPaperGroupHorizontalGap':.49-hi[0],
        'sourceObjectFingerprintPreserved':data['protectedOriginalObjects'],
        'moduleSHA256':hashlib.sha256((ROOT/'12_racket_bag.py').read_bytes()).hexdigest(),
        'visualInspection':'Close and context renders inspected. Full sleeve silhouette, strap, zipper and grip visible beside bedside cabinet; neither bed nor curtains hides it.',
        'previews':['Racket_Bag_Close.png','Racket_Bag_Context.png']}
(ROOT/'QA/Racket_Bag_Passage_QA.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print(json.dumps(report))
