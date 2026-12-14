"""Ashen Front · original Blender 4.3 model library, vertex paint and mobile export.
Run: blender --background --factory-startup --python-exit-code 2 --python forge.py
Each collection object is an editable, full-scale model. Z up in Blender, Y in the game.
The orthographic contact sheet uses scaled linked duplicates so source dimensions persist.
"""
from pathlib import Path
from math import pi, cos, sin, radians, sqrt
import struct, random, math, sys
import bpy
from mathutils import Vector, Matrix

HERE = Path(__file__).resolve().parent
OUT = HERE / 'Models'
OUT.mkdir(exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
source = bpy.data.collections.new('ASHEN FRONT | source models')
scene.collection.children.link(source)
paint = bpy.data.materials.new('Kiln | sRGB vertex colour')
paint.use_nodes = True
node = paint.node_tree.nodes.new('ShaderNodeVertexColor')
node.layer_name = 'Pigment'
bsdf = paint.node_tree.nodes.get('Principled BSDF')
bsdf.inputs['Roughness'].default_value = .69
paint.node_tree.links.new(node.outputs[0],bsdf.inputs['Base Color'])
node.location = (-400,100)
paint.diffuse_color=(.67,.64,.58,1)
V=Vector
TURN = 2*pi
white='f6eed8'; pearl='d9d6cb'; steel='8999a9'; stone='525b70'
gold='efab44'; gilt='ffdd7d'; bronze='975020'; sun='ffed97'
wine='731337'; ruby='bf2145'; rose='ea5161'; night='1b192b'; void='0e1522'
heat='ff9c27'; cyan='69effa'; lake='1fa6bc'; skin='eaad88'; lips='a03c44'
rust='8e4125'; red='d83320'; flame='ff6430'; iron='3f4143'; coal='222632'
gray='787b7c'; alloy='b0a48d'; olive='6b9b36'; lime='97c74c'; pine='355f36'
horn='f4dca0'; ember='ffaf24'; darkRed='6c231d'
models={}; stats=[]

def rgb(c):
    return tuple(bytes.fromhex(c))

def face(points, colour, tag=255):
    # The first triangle determines the outward flat normal. End rings are planar.
    ids=[]
    for p in points:
        v=tuple(p)
        if v not in mesh_index:
            mesh_index[v]=len(coords)
            coords.append(v)
        ids.append(mesh_index[v])
    if len(set(ids))<3:
        return
    faces.append(tuple(ids))
    tones.append((*rgb(colour),tag))

def join(rows, shades, tag=255, lids=True):
    n=len(rows[0])
    colours=shades if isinstance(shades,(tuple,list)) else [shades]*(len(rows)-1)
    assert len(colours)==len(rows)-1
    if lids: face(rows[0][::-1],colours[0],tag)
    for lower, upper, c in zip(rows,rows[1:],colours):
        for i in range(n):
            j=(i+1)%n
            # When the top and bottom sections have different corner insets,
            # Blender triangulates quads consistently for display and export.
            face([lower[i],lower[j],upper[j],upper[i]],c,tag)
    if lids: face(rows[-1],colours[-1],tag)

def ring(w,d,n,cut=0,phase=0):
    if n==4:
        a,b=w*.5,d*.5
        if cut:
            c=min(a,b)*cut
            return [(-a+c,-b),(a-c,-b),(a,-b+c),(a,b-c),(a-c,b),(-a+c,b),(-a,b-c),(-a,-b+c)]
        return [(-a,-b),(a,-b),(a,b),(-a,b)]
    return [(w*.5*cos(TURN*(i+.5)/n+phase),d*.5*sin(TURN*(i+.5)/n+phase)) for i in range(n)]

def body(p,w,d,h,c,top=1,n=4,cut=0,drift=(0,0),rot=0,tag=255):
    tw,td=(top,top) if isinstance(top,(int,float)) else top
    mat=Matrix.Rotation(rot,3,'Z') if rot else None
    rows=[]
    for t in (0,1):
        off=V((drift[0]*t,drift[1]*t,h*t))+V(p)
        xy=ring(w*(tw if t else 1),d*(td if t else 1),n,cut)
        rows.append([off + (mat@V((x,y,0)) if rot else V((x,y,0))) for x,y in xy])
    join(rows,c,tag)

def profile(x,y,spec,tones,n=8,cut=0,tag=255):
    rows=[]
    for z,w,d,*delta in spec:
        ox,oy = delta or (0,0)
        rows.append([(x+ox+u,y+oy+v,z) for u,v in ring(w,d,n,cut)])
    join(rows,tones,tag)

def bar(a,b,r,c,r2=None,n=6,tag=255):
    a,b=V(a),V(b)
    vec=(b-a).normalized()
    side=vec.cross(V((0,0,1)) if abs(vec.z)<.97 else V((1,0,0))).normalized()
    up=vec.cross(side)
    rows=[[v+side*x+up*y for x,y in ring(radius*2,radius*2,n)] for v,radius in [(a,r),(b,r2 if r2 is not None else r)]]
    join(rows,c,tag)

def disc(p,r,depth,c,n=10,tag=255):
    x,y,z=p
    bar((x,y,z),(x,y+depth,z),r,c,n=n,tag=tag)

def hoop(p,r,b,c,n=12,axis='Y',tag=255):
    x,y,z=p
    def point(a):
        u,v=r*cos(a),r*sin(a)
        return (x+u, y+(v if axis=='Z' else 0), z+(v if axis=='Y' else 0))
    for i in range(n):
        bar(point(i*TURN/n),point((i+1)*TURN/n),b,c,n=4,tag=tag)

def crest(p,k,tag=255):
    # The order's emblem: sunrise between twin split blades of light.
    x,y,z=p
    disc(p,.18*k,.035*k,gilt,8,tag)
    for s in (-1,1):
        for i in (0,1):
            bar((x+s*.08*k,y,z-(.19+.13*i)*k),(x+s*(.60-.18*i)*k,y,z+(.27-.27*i)*k),.095*k,gold,.028*k,4,tag)

def boot(side,orc,heavy):
    x=side*(.19 if orc else .135)
    tag=100 if side<0 else 150
    w=.265 if orc else .205
    y=-side*.03
    body((x,y+.064,0),w+.045,.40,.143,iron if orc else night,.85,cut=.3,tag=tag)
    body((x,y+.138,.08),w+.05,.225,.10,rust if orc else bronze,.82,cut=.32,tag=tag)
    profile(x,y,[(.10,w*.78,.18),(.45,w*1.03,.24),(.55,w,.22)], [gray if orc else pearl,red if orc else gold],6,tag=tag)
    body((x,y+.11,.425),w*.85,.082,.18,iron if orc else white,1.08,cut=.3,tag=tag)
    body((x,y,.51),w*.92,.24,.395,coal if orc else stone,1.18,n=6,drift=(-side*.035,-.04),tag=tag)

def sister(rank):
    for s in (-1,1): boot(s,False,rank)
    # Split cloth, longer at the back, bright contrasting inner lining.
    body((0,-.285,.20),.78,.16,1.08,wine,(.75,.65),drift=(0,.136))
    body((0,-.296,.20),.795,.17,.09,gold,(.965,1))
    for s in (-1,1):
        body((.257*s,-.015,.50),.25,.48,.47,ruby,(.53,.67),drift=(-.08*s,0),cut=.18)
    body((0,.19,.455),.195,.054,.5,wine,(1.25,1))
    body((0,.22,.48),.202,.014,.051,gold)
    profile(0,0,[(.745,.50,.35),(.90,.46,.34),(.97,.47,.35),(1.21,.652,.434),(1.35,.59,.36)],
            [pearl,gold,white,pearl],8)
    disc((0,.18,.93),.09,.05,bronze,6)
    disc((0,.23,.93),.053,.022,sun,6)
    body((0,0,1.305),.64,.46,.105,ruby,.79,n=8)
    crest((0,.24,1.19),.345)
    for s in (-1,1):
        tag=50 if s<0 else 200
        bar((s*.345,0,1.31),(s*.409,.027,1.025),.124,stone,n=6,tag=tag)
        bar((s*.41,.03,1.06),(s*.292,.326,1.12),.122,pearl,.093,n=6,tag=tag)
        bar((s*.327,.245,1.10),(s*.30,.306,1.113),.118,gold,.101,n=6,tag=tag)
        body((s*.267,.356,1.022),.178,.211,.17,night,.87,cut=.27,tag=tag)
        shoulder=.36+rank*.044
        profile(s*.355,0,[(1.155,shoulder,.399),(1.235,shoulder*1.055,.412),(1.38,shoulder*.91,.345),(1.451,shoulder*.51,.256)],
                [gold,white,gilt if rank==2 else pearl],8,tag=tag)
        if rank>0:
            bar((s*.38,-.15,1.305),(s*(.65+rank*.098),-.307,1.684),.118,gold,.015,4)
            bar((s*.42,-.13,1.286),(s*(.65+rank*.098),-.282,1.497),.105,pearl,.015,4)
    # Sculpted hood, skin and fringe with angular viewer slits.
    hood=ruby if not rank else white if rank==1 else wine
    profile(0,-.064,[(1.35,.55,.405),(1.645,.48,.48),(1.782,.332,.32),(1.84,.135,.14,0,-.045)],
            [hood,hood,hood],8)
    if rank==0:
        profile(0,.121,[(1.412,.176,.176,0,.028),(1.559,.319,.239),(1.715,.348,.209)],skin)
        for s in (-1,1):
            body((s*.068,.239,1.574),.091,.024,.032,night,.91,drift=(s*.016,0))
            body((s*.163,.158,1.42),.051,.116,.295,bronze,1.39,drift=(-s*.018,0))
        body((0,.245,1.478),.068,.02,.016,lips)
        body((0,.123,1.663),.363,.228,.050,gold,.80,cut=.27)
    else:
        profile(0,.125,[(1.404,.156,.143,0,.043),(1.566,.362,.257),(1.64,.388,.244),(1.74,.25,.205)], [white,night,gold],6)
        for s in (-1,1):
            body((s*.078,.247,1.585),.103,.027,.031,sun,drift=(s*.015,0))
        body((0,.256,1.436),.027,.035,.263,gilt,(2.6,1),drift=(0,-.018))
    if rank==2:
        hoop((0,-.198,1.618),.369,.032,gold)
        for s in (-1,0,1):
            bar((s*.213,-.18,1.834),(s*.323,-.21,2.08-abs(s)*.086),.061,gilt,.008,4)
    if rank==1:
        # Polished ceremonial mirror and solar boss
        body((-.33,.44,.625),.127,.154,.38,bronze,(4.4,1))
        body((-.33,.44,1.005),.554,.154,.452,gold,(1.067,1))
        body((-.33,.533,.784),.194,.041,.29,ruby,(2.31,1))
        body((-.33,.533,1.074),.448,.041,.333,ruby)
        crest((-.33,.561,1.19),.347)
    else:
        disc((0,.391,1.123),.147,.11,bronze)
        disc((0,.482,1.123),.111,.051,sun)
        for s in (-1,1): bar((s*.31,.395,1.087),(s*.103,.459,1.125),.054,gold,.075,n=4)

def orc(rank):
    for s in (-1,1): boot(s,True,rank)
    body((0,-.03,.71),.67,.399,.213,rust,.86,cut=.32)
    body((0,-.028,.846),.708,.426,.133,coal,cut=.3)
    body((0,.199,.849),.295,.079,.127,gray,cut=.2)
    body((0,.249,.861),.137,.05,.093,red)
    profile(0,-.041,[(.95,.585,.414),(1.256,.97,.59),(1.399,1.007,.53),(1.507,.708,.396,0,-.05)], [olive if rank==0 else iron,olive,pine])
    if rank==0:
        bar((-.314,.162,.911),(.39,.234,1.409),.075,rust,n=4)
    else:
        body((0,.182,.996),.517,.163,.285,darkRed,(1.57,1),drift=(0,.035),cut=.22)
        body((0,.284,1.208),.68,.084,.107,red,1.15)
        for j in (-1,0,1): disc((j*.183,.306,1.076),.041,.052,alloy,6)
    for s in (-1,1):
        tag=50 if s<0 else 200
        bar((s*.488,-.021,1.348),(s*.603,.043,1.012),.199,olive,.159,n=7,tag=tag)
        bar((s*.596,.038,1.074),(s*.605,.277,.74),.165,lime,.151,n=7,tag=tag)
        bar((s*.602,.157,.893),(s*.59,.241,.782),.191,red if s<0 else rust,.183,n=7,tag=tag)
        body((s*.592,.304,.596),.314,.337,.264,olive if rank<2 else iron,1.074,cut=.45,tag=tag)
        body((s*.445,.334,.678),.133,.154,.135,lime if rank<2 else alloy,cut=.3,tag=tag)
        if s<0 or rank:
            size=.441+rank*.102
            profile(s*.52,-.02,[(1.194,size,.481),(1.278,size+.06,.529),(1.48,size*.79,.456),(1.551,size*.50,.306)],
                    [coal,red if rank!=2 or s>0 else gray,flame if rank!=2 or s>0 else alloy],6,tag=tag)
            bar((s*.564,-.02,1.467),(s*.722,-.055,1.719),.098,horn,.012,5,tag)
            if rank>0: bar((s*.486,-.137,1.478),(s*.536,-.264,1.782),.088,alloy,.012,5,tag)
            for j in (0,1): disc((s*(.418+j*.15),.21,1.327),.038,.044,alloy,5,tag)
    # Wide jaw, prominent underbite, ears, temper red stripe.
    profile(0,.157,[(1.281,.427,.381),(1.549,.552,.459),(1.717,.492,.426),(1.792,.305,.236)], [olive,lime,olive])
    body((0,.353,1.264),.376,.226,.195,olive,(1.18,1),cut=.39)
    body((0,.388,1.438),.364,.161,.054,void,.87,cut=.24)
    body((0,.376,1.499),.18,.132,.12,olive,.62,cut=.31)
    for s in (-1,1):
        bar((s*.227,.124,1.578),(s*.446,.016,1.731),.092,olive,.011,4)
        body((s*.121,.357,1.582),.11,.036,.044,ember,.86,drift=(s*.027,0))
        bar((s*.018,.388,1.629),(s*.22,.323,1.714),.046,pine,.052,4)
        bar((s*.139,.425,1.387),(s*.158,.511,1.577),.06,horn,.007,5)
    if rank==0:
        for i in range(4):
            body((0,.29-i*.107,1.714),.139,.145,.176+(i==1)*.045,red,.54,drift=(0,-.068))
    else:
        body((0,.115,1.694),.572,.515,.197,red if rank==1 else iron,.659,n=8)
        body((0,.107,1.683),.60,.559,.086,iron if rank==1 else red,.92,n=8)
        for s in (-1,1):
            bar((s*.186,.146,1.813),(s*.311,.113,2.047),.084,horn,.015,5)
        if rank==2:
            body((0,-.319,.948),.725,.29,.62,coal,cut=.27)
            for s in (-1,1):
                stackpipe(s*.305,-.34,1.433,.615,.128)
            body((0,.411,1.252),.456,.152,.141,iron,(1.12,1),cut=.26)
            for i in (-1,0,1): disc((.121*i,.485,1.313),.034,.026,alloy,5)

def stackpipe(x,y,z,h,r,sacred=False):
    collar=gold if sacred else rust
    profile(x,y,[(z,2.55*r,2.55*r),(z+.15*h,2.55*r,2.55*r),(z+.19*h,2*r,2*r),
                  (z+.78*h,2*r,2*r),(z+.86*h,2.33*r,2.33*r),(z+h,2.33*r,2.33*r)],
            [collar,alloy,white if sacred else iron,red if not sacred else gilt,collar],8)
    body((x,y,z+h),1.64*r,1.64*r,.017,sun if sacred else void,n=8)

def wheel(x,y,z,r,s):
    def cyl(a,b,t,c,n=12):
        bar((x+a*s,y,z),(x+b*s,y,z),t*r,c,n=n)
    cyl(-.36*r,.32*r,1,void)
    cyl(.31*r,.378*r,.76,gray)
    cyl(.365*r,.395*r,.606,iron)
    cyl(.392*r,.435*r,.33,red,8)
    cyl(.431*r,.49*r,.171,alloy,6)
    for i in range(8):
        a=TURN*i/8
        bar((x-.322*r*s,y+.98*r*cos(a),z+.98*r*sin(a)),(x+.314*r*s,y+.98*r*cos(a),z+.98*r*sin(a)),.083*r,coal,n=4)

def transport(orc,kind):
    miner=kind==6
    heavy=kind==4
    l=3.88 if heavy else 3.02
    w=2.384 if heavy else 1.921
    b=iron if orc else stone
    c=red if orc else white
    d=rust if orc else gold
    trim=alloy if orc else ruby
    body((0,0,.298),w*.76,l*.963,.384,coal,1.12,cut=.20)
    body((0,0,.582),w*.978,l,.213,d,1.039,cut=.262)
    body((0,0,.792),w,l,.476,c,(.872,.853),cut=.24,drift=(0,-.13))
    for s in (-1,1):
        if orc:
            r=.537 if heavy else .476
            for i in ((-1,0,1) if heavy else (-1,1)):
                wheel(s*w*.501,i*(l*.5-r-.055),1.042*r,r,s)
            stackpipe(s*.425*w,-l*.353,1.014,1.163 if s>0 else .85,.165)
        else:
            body((s*w*.471,0,.091),.539,l*.961,.531,night,(1,1.02),cut=.42)
            for j in (-1,0,1):
                y=j*l*.299
                body((s*w*.51,y,.33),.596,l*.281,.194,gold,1.02,cut=.32)
                body((s*w*.51,y,.51),.605,l*.29,.477,pearl,(.864,.779),cut=.381)
                body((s*w*.51,y,.982),.304,l*.211,.044,ruby,cut=.265)
            body((s*w*.429,-l*.38,.948),.26,.55,.641,gold,(.406,.72),drift=(s*.08,-.236),cut=.27)
        body((s*w*.331,l*.427,.871),.361,.218,.152,night,cut=.19)
        body((s*w*.331,l*.48,.908),.231,.067,.076,ember if orc else sun)
    body((0,l*.279,1.124),w*.745,l*.282,.421,b,(.771,.737),drift=(0,-.221),cut=.291)
    body((0,l*.234,1.303),w*.692,l*.253,.149,void,(.869,.735),drift=(0,-.054),cut=.281)
    body((0,l*.175,1.452),w*.579,l*.204,.112,c,.92,cut=.25)
    body((0,l*.348,1.339),w*.452,.052,.068,ember if orc else cyan)
    if miner:
        body((0,-.61,1.125),1.68,1.55,.439,d,(1.162,1),cut=.12)
        body((0,-.61,1.558),1.766,1.414,.04,coal,cut=.17)
        for i in range(7):
            a=i*2.4
            x=.55*cos(a); y=-.56+.36*sin(a)
            bar((x,y,1.44),(x*1.227,y,1.92+.131*sin(i)),.203,lake if i%2 else cyan,.07,5)
        for s in (-1,1):
            bar((s*.695,.679,.716),(s*.591,1.783,.314),.111,trim,.083,4)
        body((0,1.753,.124),1.75,.443,.185,d,(.946,1),cut=.163)
        for i in range(-2,3): body((i*.339,1.936,.119),.254,.476,.139,alloy if orc else gold)
    elif heavy:
        body((0,-.407,1.165),2.139,2.309,.246,b,n=8)
        body((0,-.407,1.385),2.062,2.094,.642,c,(.785,.754),n=8)
        body((0,-.407,1.997),1.644,1.683,.136,d,.881,n=8)
        body((0,-.407,2.11),.897,.956,.195,b,.776,n=8)
        body((0,-.407,2.291),.573,.573,.093,trim,n=8)
        for s in (-1,1):
            bar((s*.499,-.565,1.792),(s*.499,.725,1.792),.291,b,.244,8)
            disc((s*.499,.682,1.792),.298,.6,d,8)
            disc((s*.499,1.25,1.792),.234,.083,void,8)
            disc((s*.499,1.32,1.792),.157,.048,heat if orc else sun,8)
            if not orc:
                bar((s*.676,-.7,1.754),(s*.883,-1.65,2.543),.232,white,.055,4)
                bar((s*.676,-.68,1.636),(s*.92,-1.751,2.215),.174,gold,.055,4)
    else:
        body((0,-.514,1.14),1.423,1.595,.613,c,.755,cut=.289)
        body((0,-.514,1.701),1.29,1.204,.113,d,cut=.266)
        if orc:
            body((0,-.514,1.786),.956,1.05,.296,iron,.867,cut=.26)
            for s in (-1,1):
                disc((s*.238,-.146,1.937),.215,.717,rust,8)
                disc((s*.238,.565,1.937),.144,.017,ember,8)
        else:
            hoop((0,-.507,1.892),.47,.091,gold)
            for s in (-1,1):
                bar((s*.479,-.252,1.254),(s*1.344,-1.484,1.912),.245,white,.052,4)
                bar((s*.503,-.301,1.113),(s*1.401,-1.481,1.684),.143,gold,.051,4)
            disc((0,-.521,1.87),.21,.141,sun)

def walker(orc):
    c=red if orc else white
    b=iron if orc else stone
    d=rust if orc else gold
    mid=alloy if orc else gilt
    glow=ember if orc else sun
    for s in (-1,1):
        x=s*.654
        y=s*.185
        leg=100 if s<0 else 150
        arm=50 if s<0 else 200
        body((x,y+.074,0),1.006,1.288,.272,coal,.906,cut=.264,tag=leg)
        body((x,y+.101,.231),.957,1.209,.255,b,.768,cut=.268,tag=leg)
        for toe in (-1,1):
            body((x+toe*.193,y+.484,.142),.311,.561,.202,mid,.749,cut=.184,tag=leg)
        bar((x,y-.171,.364),(x,y+.227,1.564),.347,b,.392,8,leg)
        body((x,y-.074,.489),.749,.791,.773,c,(1.1,1.068),drift=(0,.221),cut=.295,tag=leg)
        body((x,y+.169,1.233),.854,.897,.154,d,cut=.29,tag=leg)
        disc((x,y+.273,1.471),.384,.415,coal,8,leg)
        disc((x,y+.647,1.471),.283,.109,mid,8,leg)
        bar((x,y+.14,1.561),(s*.521,-.161,2.549),.391,b,.41,8,leg)
        bar((x+s*.19,y+.12,1.697),(s*.761,-.176,2.413),.27,c,.301,6,leg)
        bar((s*.988,0,3.594),(s*1.642,-.157,2.703),.454,b,.347,8,arm)
        bar((s*1.642,-.157,2.703),(s*1.649,.89,2.579),.38,b,.31,8,arm)
        body((s*1.66,.419,2.172),.878,1.353,.947,c,(1,.861),cut=.353,tag=arm)
        body((s*1.66,.907,2.163),.89,.153,.914,d,cut=.46,tag=arm)
        disc((s*1.66,.924,2.641),.421,.279,b,8,arm)
        disc((s*1.66,1.178,2.641),.338,.131,coal,8,arm)
        disc((s*1.66,1.291,2.641),.237,.045,glow,8,arm)
        profile(s*1.333,0,[(3.124,1.361,1.576),(3.312,1.451,1.623),(3.904,1.321,1.269),(4.12,.768,.961)],[d,c,mid if orc else pearl],8,tag=arm)
        if orc:
            for i in (-1,0,1):
                bar((s*(1.359+i*.336),.084,3.828),(s*(1.559+i*.438),-.04,4.587-abs(i)*.21),.173,horn,.019,5,arm)
            stackpipe(s*.721,-.729,3.51,1.458,.225)
            stackpipe(s*1.042,-.794,3.58,.808,.169)
        else:
            for i in range(3):
                bar((s*.879,-.517,3.192-i*.066),(s*(1.684+i*.352),-.837,5.12-.396*i),.274,white if i!=1 else gold,.039,4)
            crest((s*1.35,.721,3.562),.687,arm)
    profile(0,-.084,[(2.123,1.568,1.33),(2.471,1.883,1.514),(2.811,1.73,1.353),(3.443,2.54,1.97),(3.928,2.317,1.685),(4.158,1.542,1.175)],
            [b,d,b,c,d],8)
    disc((0,.684,3.315),.601,.334,b,10)
    disc((0,.987,3.315),.509,.122,d,10)
    disc((0,1.085,3.315),.391,.086,coal,10)
    disc((0,1.153,3.315),.243,.075,glow,8)
    body((0,.289,3.857),1.023,.859,.637,c,(.711,.803),cut=.342)
    body((0,.639,4.074),.806,.261,.245,coal,.851,cut=.476)
    body((0,.755,4.137),.639,.172,.094,glow,.807,cut=.393)
    if orc:
        for s in (-1,1): bar((s*.334,.308,4.293),(s*.678,.383,4.957),.185,horn,.026,5)
        body((0,.172,4.38),.269,.731,.325,red,.574)
    else:
        hoop((0,-.039,4.252),.726,.086,gold,14)
        body((0,.612,1.358),.527,.141,1.123,wine,(1.316,1))
        crest((0,.688,2.106),.546)

def shrine(x,y,z,w,h,colour=ruby):
    # Buttressed octagonal spire, with illuminated recesses.
    profile(x,y,[(z,1.16*w,1.16*w),(z+.13*h,w,w),(z+.45*h,w,w),(z+.49*h,.813*w,.813*w),
                 (z+.693*h,.862*w,.862*w),(z+.726*h,1.027*w,1.027*w),(z+.953*h,.149*w,.149*w),
                 (z+h,.044*w,.044*w)],[stone,pearl,gold,white,gilt,colour,gold])
    for a in range(4):
        t=a*pi/2
        body((x+.393*w*cos(t),y+.393*w*sin(t),z+.488*h),w*.083,w*.221,.189*h,heat,(1,.451),rot=t)

def furnace(x,y,z,w,h):
    profile(x,y,[(z,1.22*w,1.22*w),(z+.26*h,w,w),(z+.33*h,1.17*w,1.17*w),(z+.618*h,w,w),
                 (z+.66*h,w,w),(z+.89*h,.783*w,.783*w),(z+.94*h,.922*w,.922*w),(z+h,.91*w,.91*w)],
            [iron,rust,red,alloy,coal,rust,red])
    body((x,y,z+h),w*.66,w*.66,.02,void,n=8)
    body((x,y,z+h+.02),w*.455,w*.455,.016,heat,n=8)
    for a in range(6):
        t=a*pi/3
        body((x+.42*w*cos(t),y+.42*w*sin(t),z+.713*h),w*.109,w*.129,.126*h,ember,(1,.857),rot=t)

def arched_door(x,y,z,w,h,orc):
    # Front framing with panel insets, crown and recessed ribbed shutters
    b=iron if orc else stone
    d=rust if orc else gold
    body((x,y,z),w,.377,h*.744,b,cut=.11)
    body((x,y,z+h*.739),w,.346,h*.261,d,(.617 if orc else .083,1))
    body((x,y+.175,z),w*.751,.125,h*.699,void)
    body((x,y+.175,z+h*.697),w*.751,.13,h*.193,void,(.609 if orc else .097,1))
    for i in range(4):
        body((x,y+.236,z+h*(.164+.135*i)),w*.685,.05,h*.066,iron)
    for s in (-1,1):
        body((x+s*w*.43,y+.13,z),w*.102,.246,h*.71,red if orc else pearl,(1.142,1))
        body((x+s*w*.43,y+.249,z+h*.35),w*.067,.041,h*.328,ember if orc else sun)
    if orc:
        for j in (-2,-1,0,1,2):
            body((x+j*w*.14,y+.236,z+h*(.644+.019*abs(j))),.047*w,.112,h*.133,horn,(2.063,.905))
    else: crest((x,y+.273,z+h*.88),w*.25)

def cathedral():
    body((0,-.26,.345),4.726,4.531,2.274,pearl,(.875,.895),cut=.245)
    body((0,-.25,2.481),4.441,4.106,.221,gold,cut=.251)
    body((0,-.29,2.684),4.192,4.084,1.194,wine,(.345,.821),cut=.279)
    body((0,-.31,3.793),1.593,3.435,.176,gilt,cut=.272)
    for s in (-1,1):
        for i,y in enumerate([-1.794,.037,1.793]):
            shrine(s*2.113,y,.382,1.287,4.724 if i!=1 else 3.481)
            body((s*2.286,y,.303),1.014,.476,2.48,white,(.427,.74),drift=(-.13*s,0),cut=.216)
        for y in (-.947,.912):
            body((s*2.172,y,.93),.158,.446,1.378,stone,(1,.367),drift=(-.113*s,0))
            body((s*2.28,y,1.06),.095,.226,1.176,heat,(1,.283),drift=(-.156*s,0))
        body((s*1.254,2.046,.361),.423,1.31,2.748,pearl,(.481,.741),drift=(-s*.288,-.461),cut=.293)
        body((s*1.664,2.046,.427),.366,.652,2.352,ruby,(1,1),cut=.281)
    shrine(0,-.359,2.157,2.411,5.005)
    arched_door(0,2.004,.407,2.231,3.296,False)
    disc((0,1.759,3.631),.638,.29,bronze,12)
    disc((0,2.021,3.631),.526,.083,wine,12)
    crest((0,2.173,3.646),.766)
    for i in range(3):
        body((0,2.578+i*.267,.027),2.693+i*.254,.317,.4-i*.115,pearl)

def stronghold():
    body((0,-.238,.296),5.397,4.72,2.47,iron,(.819,.927),cut=.336)
    body((0,-.238,2.259),5.364,4.786,.517,rust,(1.018,1),cut=.336)
    body((0,-.238,2.698),5.307,4.76,.341,red,(.871,.894),cut=.336)
    for s in (-1,1):
        for j in range(3):
            body((s*2.639,1.431-j*1.456,.394),.414,1.209,2.011,red if j!=1 else rust,(.865,.76),drift=(-.396*s,0),cut=.134)
        furnace(s*1.991,-1.779,1.715,1.322,3.56 if s<0 else 3.035)
        stackpipe(s*2.03,-.413,2.865,1.613,.364)
        for j in range(2):
            x=s*(1.585+j*.722)
            body((x,1.575,.387),.713,1.03,2.453,iron,(.883,.889),cut=.273)
            bar((x,1.584,2.627),(x*1.091,1.805,4.106-j*.36),.323,horn,.032,5)
        bar((s*1.655,2.27,.383),(s*1.519,2.028,2.715),.306,rust,.254,4)
    body((0,0,3.014),3.422,3.15,1.157,iron,.72,cut=.32)
    body((0,0,4.132),2.981,2.617,.33,red,cut=.228)
    for i in (-1,0,1):
        body((i*.878,1.354,3.416),.661,.236,.303,void)
        body((i*.878,1.494,3.47),.508,.057,.168,ember)
    arched_door(0,2.112,.365,2.791,2.777,True)
    disc((0,2.176,3.119),.742,.243,coal,10)
    disc((0,2.394,3.119),.542,.14,red,10)
    for s in (-1,1): bar((s*.051,2.557,2.943),(s*.396,2.557,3.367),.105,horn,.176,4)
    bar((.301,-.256,4.337),(.301,-.256,6.646),.079,iron,n=6)
    body((-.587,-.246,5.277),1.897,.097,.987,red,(.938,1),drift=(.051,0))
    for s in (-1,1): bar((-.563+s*.294,-.159,5.566),(-.563-s*.294,-.159,6.014),.065,horn,n=4)

def building(orc,kind):
    hq=kind==0
    b=iron if orc else stone
    d=rust if orc else gold
    c=red if orc else white
    roof=darkRed if orc else wine
    mid=gray if orc else pearl
    glow=ember if orc else sun
    base=6.255 if hq else 4.065
    body((0,0,0),base,base,.291,coal,.97,cut=.274)
    body((0,0,.271),base*.98,base*.98,.161,b,.963,cut=.244)
    if hq:
        (stronghold if orc else cathedral)()
        return
    for s in (-1,1):
        for t in (-1,1):
            body((s*1.562,t*1.557,.228),.635,.636,.159,d,cut=.282)
    if kind==1:
        # Open hoist around the lift cage, cyan ore reserves and rotating drive pulley.
        body((0,-.281,.396),2.612,2.172,.652,b,.901,cut=.206)
        body((0,-.281,1.031),2.595,2.093,.216,c,cut=.204)
        body((0,0,1.231),1.961,1.961,.232,d,n=10)
        body((0,0,1.441),1.576,1.576,.161,void,n=10)
        for s in (-1,1):
            for t in (-1,1):
                bar((s*1.329,t*1.021,.421),(s*.695,t*.629,3.718),.231,c,.156,4)
                for i in (0,1):
                    q=1.25-i*.22
                    bar((s*q,t*(.968-i*.143),.953+i*1.203),(s*(q-.259),-t*(.821-i*.143),2.162+i*1.203),.064,d,n=4)
            for i in range(3):
                body((s*.933+i*.178,1.435,.396),.474,.52,.52+.178*sin(i+s),cyan if i%2 else lake,.512,n=5,drift=(s*.111,.04))
        body((0,0,3.603),1.911,1.688,.294,b,cut=.158)
        body((0,0,3.886),1.882,1.697,.153,d,cut=.156)
        body((0,0,3.963),1.54,1.54,.334,c,n=10,tag=10)
        body((0,0,4.289),.343,1.633,.167,b,tag=10)
        bar((0,0,1.927),(0,0,3.777),.153,b,n=8)
        body((0,0,1.694),.968,.968,.626,c,.71,n=8)
        body((0,0,1.573),.691,.695,.246,cyan,n=8)
    if kind in (2,3):
        elite=kind==3
        h=2.827 if elite else 2.221
        body((0,-.171,.409),3.458,3.175,h-.401,b if orc else pearl,(.943,.991),cut=.18)
        body((0,-.171,h-.228),3.636,3.308,.266,d,cut=.152)
        body((0,-.171,h),3.467,3.129,.813 if orc else 1.061,c if orc else roof,(.575 if orc else .189,.941),cut=.117)
        for i in range(4):
            y=-1.625+i*.986
            for s in (-1,1):
                bar((s*1.751,y,h+.018),(s*(.959 if orc else .319),y,h+(.793 if orc else 1.063)),.083,d,n=4)
                body((s*1.704,y,.451),.318,.241,h-.536,b if orc else stone,.716,drift=(-s*.081,0),cut=.324)
                if i<3:
                    body((s*1.647,y+.48,.967),.212,.396,h-1.186,void,(1,.826))
                    body((s*1.771,y+.48,1.062),.06,.232,h-1.386,glow,(1,.827))
        arched_door(0,1.441,.406,1.612,h-.177,orc)
        if elite:
            for s in (-1,1):
                if orc: furnace(s*1.318,1.083,1.083,1.024,3.467)
                else: shrine(s*1.222,1.096,.48,1.188,4.598)
            if orc:
                body((0,.098,3.567),1.61,1.479,.217,iron,cut=.27)
                for j in (-1,0,1): bar((j*.378,0,3.743),(j*.566,-.082,4.84-abs(j)*.259),.205,horn,.024,5)
            else: hoop((0,0,4.038),.613,.084,gold)
        else:
            body((0,-.176,h+.788 if orc else h+1.022),1.915 if orc else .683,3.184,.128,roof if orc else gold,cut=.173)
            for s in (-1,1):
                body((s*1.231,1.389,.643),.449,.201,1.312,red if orc else ruby,(1,.684),cut=.251)
                if orc: bar((s*1.164,1.343,1.968),(s*1.282,1.321,2.844),.147,horn,.02,5)
    if kind in (4,6):
        h=2.432 if kind==4 else 3.113
        body((0,-.11,.393),3.715,3.233,h-.361,b,.96,cut=.204)
        body((0,-.11,h-.213),3.892,3.332,.263,d,cut=.241)
        body((0,-.11,h+.018),3.668,3.236,.466,c,(.892,.803),cut=.239)
        arched_door(0,1.526,.416,2.881,h-.289,orc)
        for s in (-1,1):
            for i in range(4):
                y=-1.139+i*.702
                body((s*1.821,y,.572),.214,.528,h-.862,c if i%2 else mid,(1,.739),cut=.184)
                body((s*1.931,y,.844),.039,.336,h-1.686,void,cut=.144)
                body((s*1.953,y,.922),.036,.139,h-1.862,glow)
            if kind==6:
                if orc: furnace(s*1.285,-.783,h+.217,1.105,1.878)
                else: shrine(s*1.206,-.687,h-.10,1.228,2.811)
                stackpipe(s*1.201,.416,h+.461,.812,.317,not orc)
                body((s*1.584,1.292,.335),.698,.816,2.994,mid if orc else pearl,.638,drift=(-.187*s,-.124),cut=.245)
            else:
                stackpipe(s*1.187,-.866,h+.416,1.457,.294,not orc)
                stackpipe(s*1.187,-.123,h+.416,1.061,.238,not orc)
        body((0,.093,h+.434),1.693,1.951,.226,b,cut=.178)
        body((0,.112,h+.656),1.259,1.501,.04,void,cut=.249)
        for i in range(6):
            body((0,-.516+i*.253,h+.696),1.215,.116,.074,gray if orc else pearl)
        if kind==6:
            for s in (-1,1): bar((s*.429,.296,h+.693),(s*.177,.362,h+1.457),.176,d,n=4)
            disc((0,.293,h+1.539),.424,.314,b,8)
            disc((0,.59,h+1.539),.264,.067,glow,8)
    if kind==5:
        profile(0,0,[(.412,3.854,3.854),(.786,3.369,3.369),(.938,3.561,3.561),(1.778,2.94,2.94),
                      (1.914,3.036,3.036),(2.268,1.819,1.819),(2.419,1.651,1.651)],[b,d,c,d,b,glow],10)
        for i in range(8):
            a=TURN*i/8
            bar((1.766*cos(a),1.766*sin(a),.542),(1.172*cos(a),1.172*sin(a),2.148),.144,b,.104,4)
            bar((1.78*cos(a),1.78*sin(a),.772),(1.432*cos(a),1.432*sin(a),1.617),.061,cyan if orc else glow,n=4)
        profile(0,0,[(2.539,.074,.074),(3.347,1.433,1.433),(3.674,1.159,1.159),(4.314,.054,.054)],
                [lake if orc else gold, cyan if orc else sun,cyan if orc else gilt],6,tag=10)
        hoop((0,0,3.322),1.244,.104,red if orc else gold,12,tag=10)
        hoop((0,0,3.271),1.244,.072,alloy if orc else white,12,'Z',tag=10)
        for s in (-1,1):
            if orc:
                stackpipe(s*1.238,-1.285,.441,2.681,.296)
                bar((s*1.238,-1.285,3.127),(s*1.007,-1.011,3.842),.183,gray,.047,5)
            else: shrine(s*1.239,-1.201,.443,.807,3.238)

def terrain(kind):
    rng=random.Random(817)
    rocktones=['4a4247','625256','857472','af8971']
    if kind in ('rock','ore'):
        # Tilted octagonal basalt columns and broad ferrous shards.
        for i in range(12):
            a=i*2.4
            r=sqrt(i)/3.33
            x,y=r*cos(a),r*sin(a)
            w=rng.uniform(.514,.963)
            d=w*rng.uniform(.725,1.341)
            h=(1.57-.932*r)*rng.uniform(.84,1.166)
            profile(x,y,[(0,w,d),(.53*h,w*.872,d*.919,.081,.086),(.909*h,w*.816,d*.628,-.011,.117),(h,w*.571,d*.467,-.09,.099)],rocktones[i%2:i%2+3],6)
        if kind=='ore':
            for i in range(11):
                a=i*2.4
                r=sqrt(i)*.269
                x,y=r*cos(a),r*sin(a)
                w=rng.uniform(.312,.635)
                h=(2.846-r*.937)*rng.uniform(.86,1.102)
                profile(x,y,[(.625,w*.668,w*.62),(h*.692,w,w,.256*x,.26*y),(.893*h,.73*w,.69*w,.499*x,.55*y),
                              (h,.066*w,.062*w,.529*x,.591*y)],[lake,'48d8e9',cyan if i%2 else 'c8f8fc'],5)
    if kind=='stack':
        body((0,0,0),2.442,2.441,.482,iron,.94,cut=.288)
        for s in (-1,1):
            stackpipe(s*.612,-.428,.447,3.119+s,.479)
            bar((s*.612,-.428,1.912),(s*.612,.779,1.912),.208,gray,n=8)
            bar((s*.612,.779,1.912),(s*.612,.779,.303),.208,gray,n=8)
            for z in (.771,1.519): body((s*.612,.779,z),.533,.533,.115,rust,n=8)
    if kind=='ruin':
        for i,h in enumerate((2.05,2.483,1.227,.676,.814)):
            x=i*.691-1.385
            body((x,0,0),.707,.446,h,'645b58',(.919,.783),drift=(.001,.071))
            body((x,.061,h-.007),.642,.367,.077,'9e866d',(.871,.919),drift=(.047,.023))
            for s in (-1,1): bar((x+s*.141,.027,h-.126),(x+s*.239,.068,h+rng.uniform(.139,.551)),.031,rust,n=4)
        for i in range(14):
            body((rng.uniform(-1.598,1.61),rng.uniform(-.644,.762),0),rng.uniform(.224,.633),rng.uniform(.36,.82),rng.uniform(.156,.444),
                 rng.choice(rocktones),(.712,.818),rot=rng.random()*pi)
        body((-1.627,.122,0),.291,.702,2.589,iron,.83)
        bar((-1.703,.288,2.64),(1.826,.448,.187),.188,rust,n=4)

def export(name, factor=1):
    mesh=bpy.data.meshes.new(name)
    baseline=min(p[2] for p in coords)
    mesh.from_pydata([(x*factor,y*factor,(z-baseline)*factor) for x,y,z in coords], [], faces)
    if mesh.validate(verbose=True):
        raise ValueError('Bad mesh: '+name)
    mesh.update()
    mesh.calc_loop_triangles()
    mesh.materials.append(paint)
    col=mesh.color_attributes.new(name='Pigment',type='BYTE_COLOR',domain='CORNER')
    tags=mesh.attributes.new(name='Motion',type='INT',domain='FACE')
    col=mesh.color_attributes['Pigment']
    for f in mesh.polygons:
        t=tones[f.index]
        tags.data[f.index].value=t[-1]
        colour=(t[0]/255,t[1]/255,t[2]/255,1.)
        for corner in f.loop_indices: col.data[corner].color_srgb=colour
    obj=bpy.data.objects.new(name,mesh)
    source.objects.link(obj)
    models[name]=obj
    index={}; indices=[]
    for tri in mesh.loop_triangles:
        # Blender (x, y, z) to Unity (x, z, y) reverses orientation.
        a,b,c=tri.vertices
        pa,pb,pc=[mesh.vertices[i].co for i in (a,b,c)]
        n=(pb-pa).cross(pc-pa)
        if n.length<1e-8:
            raise ValueError('Degenerate polygon: '+str((name,tri.polygon_index)))
        n.normalize()
        normal=tuple(round(t,5) for t in (n.x,n.z,n.y))
        for vi in (a,c,b):
            p=mesh.vertices[vi].co
            key=(p.x,p.z,p.y,*normal,*tones[tri.polygon_index])
            indices.append(index.setdefault(key,len(index)))
    with (OUT/(name+'.bytes')).open('wb') as dst:
        dst.write(struct.pack('<ii',len(index),len(indices)))
        for key in index: dst.write(struct.pack('<6f4B',*key))
        dst.write(struct.pack('<%di'%len(indices),*indices))
    xyz=[v.co for v in mesh.vertices]
    lo=tuple(min(co[i] for co in xyz) for i in range(3))
    hi=tuple(max(co[i] for co in xyz) for i in range(3))
    assert abs(lo[2])<1e-5, (name,lo)
    stats.append('%-5s %5d verts %5d tris   %.2f × %.2f × %.2f m  [width × depth × height]'%(name,len(index),len(indices)//3,*(b-a for a,b in zip(lo,hi))))
    mesh_index.clear(); coords.clear(); faces.clear(); tones.clear()

mesh_index={}; coords=[]; faces=[]; tones=[]
for side in ('s','o'):
    green=side=='o'
    for unit in range(7):
        if unit<3: (orc if green else sister)(unit)
        elif unit==5: walker(green)
        else: transport(green,unit)
        export(side+str(unit), [1,1.067,1.16][unit] if unit<3 else 1)
    for kind in range(7):
        building(green,kind)
        export(side+'b'+str(kind))
for prop in ('rock','ore','stack','ruin'):
    terrain(prop)
    export(prop)
print('\n'.join(stats),flush=True)
(HERE/'stats.txt').write_text('\n'.join(stats)+'\n',encoding='utf8')

rows=[[p+str(i) for i in range(7)]+[end] for p,end in [('s','ore'),('o','rock'),('sb','ruin'),('ob','stack')]]
for row,names in enumerate(rows):
    for slot,name in enumerate(names):
        o=models[name]
        o.location=(slot*7.55-27,11.33-row*7.55,0)
        o['Library ID']=name
        o['Scale (metres)']=1.
source.hide_render=True
bpy.context.view_layer.update()
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            area.spaces.active.region_3d.view_distance=47
            area.spaces.active.shading.color_type='VERTEX'
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(HERE/'Ashen Front - Models.blend'),compress=True)
if '--no-preview' in sys.argv: sys.exit(0)

# Lean CPU preview. No GPU dependency on the target notebook.
scene.render.engine='CYCLES'
scene.cycles.device='CPU'
scene.cycles.samples=3
scene.cycles.max_bounces=1
scene.cycles.use_denoising=False
scene.render.threads_mode='FIXED'
scene.render.threads=2
scene.render.resolution_percentage=100
scene.render.resolution_x=1680
scene.render.resolution_y=900
scene.render.image_settings.file_format='PNG'
scene.render.filepath=str(HERE/'contact.png')
scene.view_settings.view_transform='Standard'
scene.world=bpy.data.worlds.new('Overcast ambience')
scene.world.use_nodes=True
world=scene.world.node_tree.nodes.get('Background')
world.inputs[0].default_value=(.444,.519,.704,1)
world.inputs[1].default_value=1.042
for idx, (direction,power,colour) in enumerate([
        ((4,-4,6),2.89,(1,.899,.78)),((-3,2,4),2.03,(.792,.835,1)),((-4,-6,2),.47,(1,.897,.887))]):
    light=bpy.data.lights.new('Sun'+str(idx),'SUN')
    light.energy=power; light.color=colour
    light.angle=.226
    emitter=bpy.data.objects.new(light.name,light)
    scene.collection.objects.link(emitter)
    emitter.rotation_euler=(-V(direction)).to_track_quat('-Z','Y').to_euler()
cam=bpy.data.cameras.new('Catalogue')
cam.type='ORTHO'
cam.ortho_scale=8.10
scene.camera=bpy.data.objects.new('Camera',cam)
scene.collection.objects.link(scene.camera)
scene.camera.location=(0,0,12)
# Camera straight down Z, each model tilted into frame independently.
for row,names in enumerate(rows):
    for i,name in enumerate(names):
        obj=models[name].copy()
        scene.collection.objects.link(obj)
        obj.location=(0,0,0)
        transform=Matrix.Rotation(math.radians(-62 if row<2 else -55),3,'X') @ Matrix.Rotation(math.radians(143),3,'Z')
        # In this projection +Y in source points down the contact sheet.
        pts=[transform @ v.co for v in obj.data.vertices]
        ext=[(min(p[j] for p in pts),max(p[j] for p in pts)) for j in range(3)]
        k=min(.934/(ext[0][1]-ext[0][0]),.929/(ext[1][1]-ext[1][0]))
        tx,ty=i-3.5,(1.5-row)*1.078
        obj.scale=(k,k,k)
        obj.rotation_euler=transform.to_euler()
        obj.location=(tx-k*sum(ext[0])*.5,ty-k*sum(ext[1])*.5+.042,.1-k*ext[2][0])
        font=bpy.data.curves.new('ID','FONT')
        font.body=name
        font.size=.089
        font.align_x='CENTER'
        label=bpy.data.objects.new('ID.'+name,font)
        label.location=(tx,ty-.502,.1)
        scene.collection.objects.link(label)
bg=bpy.data.materials.new('Charcoal')
bg.use_nodes=True
bg.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=(.021,.026,.042,1)
bpy.ops.mesh.primitive_plane_add(size=16,location=(0,0,0))
bpy.context.object.data.materials.append(bg)
bpy.ops.render.render(write_still=True)
