"""Compare one predeclared pair of scale runs, holding source, seed and seats fixed."""
import math, sys
from collections import defaultdict
from statistics import mean
from pathlib import Path
from balance import audit, name, read

def compare(before, after):
    path=after/'comparison.md'
    path.write_text('# 비교 보류\n\n자료 검증 미완료. 두 실험의 report.md와 설정을 확인하세요.',encoding='utf8')
    if not all([audit(before),audit(after)]):
        raise ValueError('불완전한 실험')
    a,b=[read(f/'manifest.json') for f in (before,after)]
    if a['revision']!=b['revision'] or a['jobs']!=b['jobs'] or a['scale']==b['scale']:
        raise ValueError('동일 소스, 동일 편성 및 시드, 서로 다른 길목 배율이 필요합니다.')
    groups=defaultdict(list)
    for i in range(0,len(a['jobs']),2):
        j=a['jobs'][i]
        runs=[[read(f/f'{k:06}.json') for k in (i,i+1)] for f in (before,after)]
        if runs[0][0]['unity']!=runs[1][0]['unity']: raise ValueError('Unity 버전 불일치')
        scores=[(int(l['winner']=='left')+int(r['winner']=='right'))/2 for l,r in runs]
        times=[(l['seconds']+r['seconds'])/2 for l,r in runs]
        groups[name(j,'left'),name(j,'right')].append((scores[1]-scores[0],times[1]-times[0]))
    lines=['# 길목 배율 변경 비교','',f"{a['revision']} · {a['scale']} → {b['scale']} · {a['level']} · {a['mode']}",'',
           '|A / B|시드 쌍|A 승률 변화|동시 95% 구간|평균 시간 변화|판정|','|---|---:|---:|---:|---:|---|']
    for (x,y),values in groups.items():
        n=len(values)
        d,t=map(mean,zip(*values))
        rad=math.sqrt(2*math.log(2*len(groups)/.05)/n)
        lo,hi=max(-1,d-rad),min(1,d+rad)
        verdict='불확실'
        if n<30 or (a['mode']=='2v2' and n%4): verdict='보류'
        elif lo>.05: verdict='A 상승'
        elif hi<-.05: verdict='A 하락'
        elif lo>=-.05 and hi<=.05: verdict='±5%p 이내'
        lines.append(f'|{x} / {y}|{n}|{100*d:+.1f}%p|{100*lo:.1f}~{100*hi:.1f}%p|{t:+.1f}초|{verdict}|')
    lines+=['','동일 시드의 좌우 교대 평균 차이(−1~1)에 Hoeffding 및 상성 수 Bonferroni 보정. 사전 지정한 두 배율에 한정. 종료 시간 변화는 기술 통계. 별도 배율 비교를 반복하면 추가 보정 필요.']
    path.write_text('\n'.join(lines)+'\n',encoding='utf8')
    return path

if __name__=='__main__': print(compare(Path(sys.argv[1]),Path(sys.argv[2])))
