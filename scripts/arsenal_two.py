# Two players: the guest fires the 2.20.0 oddities, and both games must see the same thing happen.
import json,os
R=os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)),'..'))+'/tests/v40/'
s=open(R+'two_snare.scenario.jsonc',encoding='utf-8').read(); peers=json.loads(s[s.index('\n')+1:])['peers']; src='Thunderbolt Systems'
g=lambda d:dict({"on":"guest"},**d)
def both(log,since,within,label,guest=True): return ([g({"check":{"log":log,"source":src,"since":'g'+since},"within":within,"label":label+", guest"})] if guest else [])+[{"check":{"log":log,"source":src,"since":since},"within":within,"label":label+", host"}]
cars=[]
def spawn(n,typ,ahead,left=0): cars.append((n,ahead,left)); return {"sleep":.1} # stands there from the start, in front of the guest: the host's own heading wanders
def pic(n,cam): return [{"camera":cam},{"sleep":.4},{"screenshot":{"name":"h_"+n}},g({"screenshot":{"name":"g_"+n}})]
orb=lambda t,d,h=300,p=10:{"mode":"orbit","target":t,"distance_m":d,"hdg_deg":h,"pitch_deg":p}
def fire(i,m,secs=.2): return [g({"act":{"station":i}}),{"sleep":.4},g({"record":{"path":"own.station.name"}}),g({"record":{"path":"own.hp_frac"}}),g({"record":{"path":"own.alt_agl_m"}}),{"mark":{"label":m}},g({"mark":{"label":"g"+m}}),g({"act":{"fire":secs}})]
def write(name,keys,y,alt,parts):
    m=json.load(open(R+'two_snare.mission.json',encoding='utf-8')); v=json.load(open(R+'two_lance.mission.json',encoding='utf-8'))['vehicles'][0]; m['vehicles']=[json.loads(json.dumps(dict(v,type='HLT-R',UniqueName=q,globalPosition={'x':27922-l,'y':150,'z':-19300+d}))) for q,d,l in cars]; cars.clear(); m['missionSettings']['allowEventContent']=True; a=m['aircraft'][1]; a['globalPosition']['y']=y
    a['savedLoadout']['Selected']=[{'Key':''}]+[{'Key':f'BlueThunder_A{k}_Pod'} for k in keys]+[{'Key':''}]*(8-len(keys)); json.dump(m,open(R+name+'.mission.json','w',encoding='utf-8'),indent=1)
    st=[{"mark":{"label":"start"}},g({"mark":{"label":"gstart"}}),{"require":{"path":"net.players","eq":2}},g({"require":{"path":"own.type","eq":"BlueThunder"}}),{"fly":{"mode":"hold","hdg_deg":0,"alt_agl_m":200}},g({"fly":{"mode":"hold","hdg_deg":0,"alt_agl_m":alt}}),{"sleep":6},g({"record":{"path":"own.alt_agl_m"},"label":"guest height"}),g({"record":{"path":"own.hdg_deg"},"label":"guest heading"})]
    for p in parts: st+=p
    st+=[{"check":{"path":"net.error_kicks","eq":0},"for":3},{"check":{"not":{"log":"Exception","since":"start"}},"label":"no errors, host"},g({"check":{"not":{"log":"Exception","since":"gstart"}},"label":"no errors, guest"})]
    open(R+name+'.scenario.jsonc','w',encoding='utf-8').write('// Two players: the guest fires, both games see it.\n'+json.dumps({"mission":name+".mission.json","peers":peers,"timeout":300})[:-1]+',"steps":[\n'+',\n'.join(json.dumps(x) for x in st)+']}\n')
write('two_ars1',[25,28,30,10],156,9,[
 [spawn("P0","MBT1",27,1.86),{"sleep":1.5}]+fire(1,"p")+[{"sleep":.2}]+pic("punch",orb("Agentic_Peer2",30,250))+both("punch lands","p",4,"one hit",False),
 [spawn("F0","HLT-R",60,-1.86),{"sleep":1.5}]+fire(3,"f",3)+[{"sleep":.6}]+pic("jet",orb("Agentic_Peer2",60,250))+both("flames on","f",6,"jet"),
 fire(0,"b")+[{"sleep":1}]+pic("shell",orb("Agentic_Peer2",45,300))+both("bubble up","b",4,"shell"),
 [spawn("S0","HLT-R",500),{"track":{"unit":"S0"}},{"sleep":2},g({"act":{"target":"S0"}}),{"sleep":1}]+fire(2,"s")+[{"sleep":4.3}]+pic("sky",orb("S0",160))+both("beam called","s",8,"call")+[{"sleep":4},{"check":{"path":"truth.units.S0.alive","eq":False},"within":6,"label":"tank gone"}]])
write('two_ars2',[26,24,20,29],345,200,[
 [spawn("H0","HLT-R",290),spawn("H1","HLT-R",310,30),{"sleep":1}]+fire(0,"h")+both("hole open","h",14,"opens")+[{"sleep":2}]+pic("open",orb("Agentic_Peer2",120))+both("hole shut","h",16,"shuts"),
 [spawn("D0","MBT1",40),spawn("D1","HLT-R",70,30),{"sleep":1}]+fire(1,"d")+both("discs out","d",14,"splits",False)+[{"sleep":1.5}]+pic("discs",orb("Agentic_Peer2",120)),
 [spawn("B0","MBT1",50,20),spawn("B1","HLT-R",70,-20),{"sleep":1}]+fire(3,"m")+both("disco opens","m",12,"opens")+[{"sleep":4}]+pic("party",orb("Agentic_Peer2",40,250,-6))+[{"sleep":3}]+pic("party2",orb("Agentic_Peer2",40,250,-6))+both("party over","m",60,"ends",False)])
