import os,kit,units,angelic,all,icons
P=dict(AngelServant=(3.0,1.15),Warden=(2.6,1.3),Radiant=(2.4,1.35),Bulwark=(3.0,1.35),Phantom=(2.6,1.2),SkyBlade=(3.8,2.0),Ark=(5.6,2.4),Seraph=(4.4,2.3),Choir=(2.6,1.35),Guardian=(3.2,1.4),Sentinel=(3.3,1.36))
for n,(o,cz) in P.items():
    kit.STYLE='color'
    icons.frame_icon(icons.portrait(n,'idle',.1,'SE',o,cz),'#fff3c4','#c79a3a','#ffffff',f'out/color/icons/Unit_{n}.png')
