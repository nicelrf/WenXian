"""Field tools and seasonal ornaments. Dimensions in actor space."""
from studio import *
import random
bronze=mat('805331',.74,.34)
bronzed=mat('62402c',.64,.29)
verdigris=mat('206259',.34,.30)
enamel=mat('143b3e',.42,.24)
leaf=mat('55b48f',.28,.30)
fire=mat('ff5509',.1,.21,1.35)
heart=mat('ffbd36',.08,.18,2.8)
pearl=mat('ffe9a8',.27,.21)
silk=mat('aa2021',.07,.41)
def black():ball((0,0,0),(1.11,1.11,.63),mat('151824',.16,.21))
def white():ball((0,0,0),(1.11,1.11,.65),porcelain)
def pebble():ball((0,0,0),(1.46,.94,.69),mat('7e8788',.08,.48),(.34,.2,0))
def fan():
    # Pleated paper, gold-edged side guards and hand-painted branches.
    def p(a,r,y=0):return (r*sin(a),y+.23*r*cos(a),r*cos(a))
    n=18
    angles=[-1.14+i*2.28/n for i in range(n+1)]
    for i,a in enumerate(angles):
        y=.18*(i%2)
        if i<n:
            b=angles[i+1]
            vs=[p(a,3.4,y),p(a,9.65,y),p(b,9.65,.18-y),p(b,3.4,.18-y)]
            mesh('leaf',vs,[(0,1,2,3)],paper if i%2 else mat('eabf89'))
            for rr in (9.46,3.62,8.99):rod(p(a,rr,y-.05),p(b,rr,.15-y),.08,brass)
        if i in (0,n) or i%2==0:rod((0,0,0),p(a,9.78 if i in (0,n) else 3.8,-.04),.21 if i in (0,n) else .12,darkwood if i in (0,n) else wood)
    for i in range(13):
        a=-1+i*.13;r=5.85+1.03*sin(i*.51)+.18*i
        if i:tube([last,p(a,r,-.18)],.118,ink)
        last=p(a,r,-.18)
        if i%2:ball(p(a-.04,r+.48,-.27),(.64,.14,.28),verdigris,(0,a+.12,0))
        if i in (1,3,8,10):ball(p(a,r-.45,-.3),(.39,.20,.42),red)
    ball((0,-.19,.2),.45,gold)
    tube([(0,0,0),(.28,0,-.86),(-.18,0,-1.44)],.114,red)
    ball((-.16,0,-1.45),.38,jade)
    lathe((-.13,0,-3.28),[(0,0),(.51,0),(.44,.56),(.17,1.47),(0,1.5)],silk)


def blade():
    metal=mat('aad2d6',.66,.23)
    glint=mat('e6fdff',.48,.18)
    blue=mat('448197',.71,.33)
    # Each side of the central spine has a bevel and its own specular response.
    for s in (-1,1):
        pts=[(1.7,1.22),(3.1,1.26),(15,.94),(19,.73),(23,.01)]
        for (a,r),(b,q) in zip(pts,pts[1:]):
            for y in (-1,1):
                mesh('polished bevel',[(a,.34*y,0),(a,.11*y,s*r*.74),(b,.11*y,s*q*.74),(b,.34*y,0)],[(0,1,2,3)],metal if s==-1 else blue)
                mesh('honed edge',[(a,.11*y,s*r*.74),(a,0,s*r),(b,0,s*q),(b,.11*y,s*q*.74)],[(0,1,2,3)],glint)
        tube([(1.5,-.44,s*.83),(4.4,-.31,s*.65),(3.9,-.34,s*.23),(6.3,-.41,0)],.087,gold)
        tube([(1.2,-.18,s*.48),(.75,0,s*1.98),(1.13,.03,s*2.92),(2.71,.1,s*3.47)],.38,brass)
        tube([(1.16,-.36,s*1.43),(1.45,-.16,s*2.52),(2.96,-.12,s*3.46)],.18,gold)
        ball((1.65,-.17,s*2.87),(.61,.31,.43),jade)
    def shaft(x,l,r,m):cyl((x,0,0),r,l,m,.06,(0,pi/2,0))
    shaft(-1.34,5,.49,ebony)
    for k in range(11):
        ring((-3.2+.36*k,0,0),.48,.09,brass if k in (0,10) else verdigris,(.15,1.3,0))
    shaft(1.24,1.2,1.06,gold);shaft(2.02,.57,1.08,bronzed)
    ball((1.16,-.93,0),(.83,.56,.89),gold)
    ball((1.16,-1.24,.18),(.62,.47,.62),jade)
    shaft(-3.67,.69,.74,gold)
    ball((-4.37,0,0),(.84,.69,.81),jade)
    tube([(-4.5,0,0),(-5.29,0,-.6),(-5.8,0,-.73),(-6.6,0,-.96)],.13,brass)
    ball((-6.31,0,-.92),.42,gold)
    for k in range(7):
        tube([(-6.6,0,-.95),(-7.6,0,-1.49+k*.08),(-9.53,k*.06,-2.4+k*.31),(-11.52+sin(k*35)*.29,0,-2.6+k*.26)],.14,red if k%3 else silk)
def flower():
    # Single plum branch with two blossoms, a bud and sculpted leaves.
    tube([(0,0,-.76),(-.1,0,.74),(.57,.12,2.34),(1.05,.02,3.57),(1.02,0,6.2)],.19,mat('48502a'))
    tube([(.27,0,1.6),(-1.58,0,3.32),(-2.3,0,4.92)],.16,mat('535125'))
    for pos,r,clr in [((-1.97,0,1.84),.67,'316932'),((2.41,0,2.8),-.75,'517934'),((-2.58,.13,3.76),.85,'2c6835')]:
        ball(pos,(1.58,.38,.74),mat(clr),(.19,r,0))
        rod((pos[0]-cos(r),-.33,pos[2]+sin(r)),(pos[0]+cos(r),-.33,pos[2]-sin(r)),.035,mat('b3ba5f'))
    ball((1.24,0,7.9),(.71,.67,1.11),mat('d12e53'),(.26,.14,.1))
    for x,z,d in ((.97,5.51,1),(-2.29,4.77,.66)):
        for i in range(10):
            a=tau*(i%5)/5+(i//5)*.50
            r=d*(1.54 if i<5 else .82)
            p=(x+r*cos(a),-.4-i//5*.76,z+r*sin(a))
            ball(p,(r*.94,.55*d,r*.81),mat('f391a1' if i<5 else 'fff0df'),(0,-a,0))
        ball((x,-1.68,z),d*.68,mat('f79136'))
        for i in range(7):
            a=tau*i/7
            ball((x+.58*d*cos(a),-2.04,z+.58*d*sin(a)),.14*d,pearl)
def fish():
    # Side profile, pearly belly, cinnabar patches and a forked tail.
    china=mat('fff4d1',.18,.26)
    vermilion=mat('dc4515',.1,.31)
    orange=mat('fc8a2f',.09,.23)
    lathe((0,0,0),[(0,-3.65),(.68,-3.07),(1.24,-1.68),(1.69,-.41),(1.88,1.1),
        (1.48,2.79),(.86,3.92),(.52,4.2),(0,4.32)],china).scale=(1,.63,1)
    ball((.69,-.18,2.41),(.83,.82,1.71),vermilion,(0,-.24,0))
    ball((.47,-.94,3),.43,brass)
    ball((.47,-1.22,3),.335,ebony)
    ball((.36,-1.51,3.03),.095,porcelain)
    for sign in (-1,1):
        ball((sign*1.05,-.07,-4.34),(.79,.33,2.23),vermilion,(0,-sign*.5,0))
        for i in range(3):
            tube([(0,-.39,-2.91),(sign*(.88+i*.21),-.39,-4.3),(sign*(1.15+i*.36),-.18,-5.85+i*.18)],.065,orange)
    ball((1.84,-.01,.23),(.77,.39,2.13),vermilion,(0,-.33,0))
    tube([(-1.41,-.42,2),(-.64,-1,1.55),(.21,-1.27,1.52),(1.33,-.76,1.97)],.095,brass)
    for i in range(4):
        for j in range(4):
            x=(j-1.5)*.71+.19*(i%2)
            ball((x,-1.09+.22*x*x+.085*i,.92-i*.64),(.49,.17,.46),vermilion if i*4+j in (2,3,5,6,9,12,13) else china)
    ball((-1.13,-1.09,-.08),(.64,.28,1.43),orange,(0,.75,0))
def float_tip():
    lathe((0,0,0),[(0,-3),(.14,-3),(.26,-1.48),(.72,-.42),(.76,.33),(.39,1.3),(.14,1.62),(.11,3.3),(0,3.42)],red)
    for z,r,h,m in [(-.56,.74,.39,porcelain),(.36,.78,.18,brass),(2,.16,.47,ink),(2.6,.16,.44,porcelain)]:
        cyl((0,0,z),r,h,m)
def cane(base):
    bamboo=mat('c78438',.05,.41)
    lacquer=mat('3a2823',.07,.33)
    r=.58 if base else .37;end=.37 if base else .14
    half=12
    o=lathe((0,0,0),[(0,-half),(r,-half),(end,half),(0,half)],bamboo)
    o.rotation_euler=(0,pi/2,0)
    for i in range(4):
        x=-11+6*i
        rad=r+(end-r)*(x+12)/24
        for off,h,m in ((-.08,.51,lacquer),(.25,.23,gold)):
            cyl((x+off,0,0),rad+.079,h,m,.033,(0,pi/2,0))
    if base:
        cyl((-9.5,0,0),.74,5,ebony,.18,(0,pi/2,0))
        for j in range(5):ring((-11.38+j*.89,0,0),.74,.087,gold if j in (0,4) else brass,(0,1.57,0))
    else:ring((12,0,0),.3,.126,brass,(pi/2,0,0))
def rod_base():cane(True)
def rod_tip():cane(False)

