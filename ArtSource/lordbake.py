"""monarchs with team colours: python lordbake.py base|xmas|seol|summer NAME..."""
import sys,kit,lords,common
skin=sys.argv[1] if __name__=='__main__' else None
def setup(n,sk):
    """paint the monarch's trademark cloth in the team colour"""
    if sk=='summer': import summer_lords
    c=summer_lords.LORDS[n] if sk=='summer' else lords.LORDS[n]
    if not getattr(c,'sashed',False):
        kit0=c.kit_
        def kit_(s):
            kit0(s); s.on('chest',common.torus(.3,.1,'team'),(0,0,.1)); s.on('pelvis',common.torus(.43,.05,'team'),(0,0,.0)); s.on('chest',common.torus(.29,.075,'team'),(0,0,-.3)); s.on('chest',common.torus(.23,.085,'team'),(0,0,.09))
            if n=='SkyGod': s.on('pelvis',common.torus(.565,.08,'team'),(0,0,-.72))
        c.kit_=kit_; c.sashed=True
if __name__=='__main__':
    for n in sys.argv[2:]:
        setup(n,skin)
        if skin=='base': lords.bake(n,'base')
        elif skin=='summer':
            kit.RICH=True; lords.OUT=.75; import summer_lords; summer_lords.bake(n)
        else: kit.RICH=True; lords.OUT=.75; lords.bake(n,skin)
