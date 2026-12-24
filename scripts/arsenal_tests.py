# Writes the tests of the 2.20.1 weapons: four of them on the four wing places, no nose gun, one target after another.
import json,os
R=os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)),'..'))+'/tests/v40/'
base=json.load(open(R+'tether.mission.json',encoding='utf-8-sig'))
def orbit(d,h,p,t='own',f=50): return {"camera":{"mode":"orbit","target":t,"distance_m":d,"hdg_deg":h,"pitch_deg":p,"fov_deg":f}}
game={"camera":{"mode":"game"}}
def shot(n): return {"screenshot":{"name":n}}
def spawn(n,kind,typ,ahead,left=0,**k): return {"spawn":dict({"kind":kind,"type":typ,"faction":"Boscali","back_m":-ahead,"left_m":left,"name":n},**k)}
def alive(n,label): return {"record":{"path":f"truth.units.{n}.alive"},"label":label}
def mission(name,keys,y,event):
    m=json.loads(json.dumps(base)); m['missionSettings']['allowEventContent']=event; a=m['aircraft'][0]; a['globalPosition']['y']=y
    a['savedLoadout']['Selected']=[{'Key':''}]+[{'Key':f'BlueThunder_A{k}_Pod'} for k in keys]+[{'Key':''}]*(8-len(keys))
    json.dump(m,open(R+name+'.mission.json','w',encoding='utf-8'),indent=1)
def write(name,keys,alt,y,parts,event=False,pitch=None,timeout=300):
    mission(name,keys,y,event); hold={"mode":"hold","hdg_deg":0,"alt_agl_m":alt}
    if pitch is not None: hold["pitch_deg"]=pitch
    steps=[{"mark":{"label":"start"}},{"require":{"path":"own.type","eq":"BlueThunder"}},{"fly":hold},{"wait":{"path":"fly.alt_err_m","near":0,"tol":max(3,alt*.06)},"timeout":70,"hold":3},{"freeze":{}},orbit(6.5,335,-4,f=40),shot('0_front'),orbit(6.5,205,-4,f=40),shot('0_rear'),game,{"unfreeze":{}}]
    for i,p in enumerate(parts): steps+=[{"mark":{"label":f"w{i}"}},{"act":{"station":i}},{"record":{"path":"own.station.name"}},{"record":{"path":"own.station.ammo"},"label":f"ammo before {i}"}]+p+[{"record":{"path":"own.station.ammo"},"label":f"ammo after {i}"},game]
    steps+=[{"record":{"path":"own.hp_frac"},"label":"health at the end"},{"check":{"not":{"log":"Exception","since":"start"}},"label":"no errors"}]
    plug=["../../tools/blueprinter","../../next/plugin40","content:../../next/BT-01 Thunderbolt_2.21.0.nobp host=com.nikkorap.blueprinter keys=BlueThunder"]
    head={"mission":name+".mission.json","mods":"clean","plugins":plug,"speed":1,"timeout":timeout,"measure":True}
    open(R+name+'.scenario.jsonc','w',encoding='utf-8').write(json.dumps(head)[:-1]+',"steps":[\n'+',\n'.join(json.dumps(s) for s in steps)+']}\n')
def aim(n,typ,ahead,left=0,**k): return [spawn(n,"vehicle",typ,ahead,left,**k),{"track":{"unit":n}},{"sleep":.5},{"wait":{"path":f"contacts.{n}.live","eq":True},"timeout":25},{"act":{"target":n}},{"sleep":1.2}]
def gun(i,typ,ahead,secs,cam=(9,320,6),again=True):
    n=f"T{i}"; return aim(n,typ,ahead,(1.35,1.86,-1.35,-1.86)[i])+[shot(f'{i}_a_aim'),{"act":{"fire":secs}},{"sleep":min(.6,secs*.5)},shot(f'{i}_b_firing'),orbit(*cam),{"sleep":.15},shot(f'{i}_c_side'),{"sleep":secs+.6},game]+([{"act":{"fire":secs}}] if again else [])+[{"sleep":secs+1},shot(f'{i}_d_after'),alive(n,f'target {i} alive')]
write('w_a',[1,2,3,4],4.5,150,[gun(0,"HLT-R",330,2),gun(1,"HLT-R",170,2.5),gun(2,"HLT-R",150,1.5),gun(3,"MBT1",125,6)])
write('w_b',[5,6,7,9],4.5,150,[gun(0,"HLT-R",300,1.7),gun(1,"MBT1",140,4),gun(2,"HLT-R",130,2),gun(3,"MBT1",115,5)])
write('w_c',[11,12,10,28],4.5,150,[gun(0,"HLT-R",187,.5),gun(1,"MBT1",106,.3,again=False),gun(2,"HLT-R",70,3),gun(3,"MBT1",24,.2,again=False)],event=True)
def missile(i,tgt,wait,watch=3.0): n=f"T{i}"; return tgt(n)+[shot(f'{i}_a_aim'),{"act":{"fire":.25}},{"sleep":.35},orbit(11,300,8),shot(f'{i}_b_away'),{"sleep":watch},orbit(60,300,12,n),{"sleep":.2},shot(f'{i}_c_target'),{"wait":{"path":f"truth.units.{n}.alive","eq":False},"timeout":wait,"optional":True} if False else {"sleep":wait},shot(f'{i}_d_after'),alive(n,f'target {i} alive')]
veh=lambda typ,ahead,left=0:(lambda n:aim(n,typ,ahead,left))
air=lambda ahead,down=0,**k:(lambda n:[spawn(n,"aircraft","COIN",ahead,0,down_m=down,**k),{"track":{"unit":n}},{"wait":{"path":f"contacts.{n}.live","eq":True},"timeout":15},{"act":{"target":n}},{"sleep":.8}])
write('w_d',[13,19,16,15],150,280,[[spawn("T0","vehicle","HLT-R",1000)]+[{"sleep":1},{"act":{"fire":.25}},{"sleep":1},game,{"sleep":1.5},shot('0_b'),{"sleep":2},shot('0_c'),{"sleep":2},shot('0_d'),{"sleep":4}],missile(1,veh("MBT1",1600),9),missile(2,veh("MBT1",3200,150),40),missile(3,veh("HLT-R",5000,-200),22)],pitch=-6)
write('w_e',[14,17,21,20],200,330,[missile(0,air(1500,0,speed_mps=80,hdg_deg=20),8,1.2),missile(1,air(-1400,0,speed_mps=80,hdg_deg=20),9,1.2),missile(2,veh("HLT-R",260),12),missile(3,veh("HLT-R",1700,200),45,3)])
def bomb(i,typ,wait,spread=((0,0),(35,20),(-40,30))): return [spawn(f"T{i}{j}","vehicle",typ,x,z) for j,(x,z) in enumerate(spread)]+[{"sleep":1.5},{"act":{"fire":.25}},{"sleep":1.1},orbit(16,300,-20),shot(f'{i}_b_away'),{"sleep":wait*.45},orbit(130,300,16,f"T{i}0"),{"sleep":.2},shot(f'{i}_c'),{"sleep":wait*.2},shot(f'{i}_d'),{"sleep":wait*.35+3},shot(f'{i}_e')]+[alive(f"T{i}{j}",f'target {i}{j} alive') for j in range(len(spread))]
write('w_f',[23,22,24,18],200,330,[bomb(0,"HLT-R",9),bomb(1,"HLT-R",9),bomb(2,"MBT1",10),missile(3,air(4000,0,speed_mps=80,hdg_deg=20),14,1.5)])
beam=aim("T2","MBT1",500)+[{"act":{"fire":.2}},{"sleep":2},orbit(330,300,10,"T2"),{"sleep":2.4},shot('2_b'),{"sleep":1},shot('2_c'),{"sleep":1},shot('2_d'),{"sleep":2.5},shot('2_e'),alive("T2",'target 2 alive'),{"act":{"fire":.2}},{"sleep":1}]
cow=[spawn("T1","vehicle","HLT-R",170),{"sleep":1},{"act":{"fire":.2}},{"sleep":.4},orbit(12,300,4),shot('1_b'),game,{"sleep":.5},shot('1_c'),{"sleep":.8},shot('1_d'),{"sleep":1},shot('1_e'),{"sleep":3},alive("T1",'target 1 alive')]
shell=[{"act":{"fire":.2}},{"sleep":1},{"spawn":{"kind":"missile","type":"AAM1","faction":"Boscali","back_m":-2200,"target":"own","speed_mps":300,"name":"M0"}},{"sleep":1.2},shot('0_b_inside'),orbit(24,300,8),{"sleep":.2},shot('0_c'),{"sleep":3},shot('0_d'),{"sleep":4},shot('0_e'),{"record":{"path":"own.hp_frac"},"label":"health inside"},{"sleep":5}]
hole=[spawn(f"H{j}","vehicle","HLT-R",165+x,z) for j,(x,z) in enumerate(((0,30),(40,-20),(-50,10)))]+[{"sleep":1},{"act":{"fire":.2}},{"sleep":1.5},orbit(150,300,14,"H0"),{"sleep":4},shot('3_b'),{"sleep":2},shot('3_c'),{"sleep":2.5},shot('3_d'),{"sleep":5},shot('3_e')]+[alive(f"H{j}",f'target 3{j} alive') for j in range(3)]
write('w_g',[25,27,30,26],60,200,[shell,cow,beam,hole],event=True)
party=[spawn(f"D{j}","vehicle",t,40+x,z) for j,(t,x,z) in enumerate((("HLT-R",0,30),("MBT1",20,-6),("HLT-R",90,40),("MBT1",20,-60)))]+[{"sleep":1},{"act":{"fire":.2}},{"sleep":4},orbit(38,250,-8,"D1"),shot('0_b'),{"sleep":2.2},shot('0_c'),{"sleep":2.3},shot('0_d'),{"sleep":8},shot('0_e'),{"sleep":22},shot('0_f')]+[alive(f"D{j}",f'target 0{j} alive') for j in range(4)]
rain=[spawn("R0","vehicle","HLT-R",70),spawn("R1","vehicle","HLT-R",85,8),{"sleep":1.5},{"act":{"fire":3}},{"sleep":.8},orbit(26,300,12),shot('1_b'),{"sleep":1},shot('1_c'),{"sleep":3},alive("R0",'target 10 alive'),alive("R1",'target 11 alive')]
write('w_h',[29,8],60,200,[party,rain],event=True)
def row(i,secs,typ="HLT-R"):
    o=(1.35,1.86,-1.35,-1.86)[i]; at=((140,o),(180,-o),(240,o))
    return [spawn(f"R{i}{a}","vehicle",typ,d,l) for a,(d,l) in enumerate(at)]+[{"sleep":1.5},{"act":{"fire":secs}},{"sleep":secs+.5},{"act":{"fire":secs}},{"sleep":secs+1},shot(f'{i}_after')]+[alive(f"R{i}{a}",f'row {i} {a} alive') for a in range(3)]
write('w_i',[1,3,6,9],4.5,150,[row(0,3),row(1,3),row(2,4),row(3,5)],pitch=-1)
