"""Python 3.10+. Build the actual Unity player, schedule paired trials, audit raw results."""
import argparse, hashlib, itertools, json, math, os, platform, statistics, subprocess, sys, time
from collections import Counter, defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
RACES = ['Humanic', 'Demonic', 'Angelic']
METRICS = ['kills','lostArmy','lostWorkers','iron','oil','outpostsBuilt','outpostsLost',
           'works','damage','centerSeconds','towerSeconds','firstOutpost','peakPower']
LABELS = '처치 병력손실 일꾼손실 철 석유 거점건설 거점손실 길목건설 피해량 중앙보유초 탑보유초 첫거점초 최고전력'.split()
MEAN = statistics.mean

def save(path, obj):
    tmp = path.with_suffix('.tmp')
    tmp.write_text(json.dumps(obj, ensure_ascii=False, indent=2, allow_nan=False), encoding='utf8')
    tmp.replace(path)

def read(path):
    return json.loads(path.read_text(encoding='utf-8-sig'))

def schedule(mode, pairs, seed, limit, level):
    teams = [(r,'') for r in RACES] if mode == '1v1' else list(itertools.product(RACES, repeat=2))
    jobs = []
    for k in range(pairs):
        for i,(a,b) in enumerate(itertools.combinations(teams,2)):
            lane = k % 2 if mode == '2v2' else 0
            other = (k//2)%2 if mode == '2v2' else 0
            for l,r,x,y in [(a,b,lane,other),(b,a,other,lane)]:
                jobs.append(dict(left=l[0],mateLeft=l[1],right=r[0],mateRight=r[1],
                                 lane=x,otherLane=y,team=mode=='2v2',seed=seed+100*k+i,
                                 level=level,limit=limit))
    return jobs

def validate(j, r, scale):
    if r.get('status') != 'ok': return r.get('status') if r.get('status') in ('timeout','wall','error','crash','missing') else 'invalid'
    try:
        if r.get('error') or not r['build'] or not r['unity'] or r['scale'] != scale: return 'invalid'
        if any(j[k]!=r[k] for k in ('seed','team','level')): return 'invalid'
        if not (0 < r['seconds'] <= j['limit']+.05) or r['winner'] not in ('left','right'): return 'invalid'
        if not (r['firstDamage']==-1 or 0<=r['firstDamage']<=r['seconds']): return 'invalid'
        for side,slot,lane in [('left','mateLeft','lane'),('right','mateRight','otherLane')]:
            s = r[side]
            if (s['race'],s['mate'],s['lane']) != (j[side],j[slot],j[lane]): return 'invalid'
            if not s.get('plan') or (j['team'] and not s.get('matePlan')): return 'invalid'
            for key in METRICS:
                if not math.isfinite(s[key]) or (s[key]<0 and not (key=='firstOutpost' and s[key]==-1)): return 'invalid'
        return 'ok'
    except (KeyError,TypeError,ValueError): return 'invalid'

def name(j,side):
    return '+'.join(filter(None,[j[side],j['mate'+side.title()]]))

def audit(folder):
    meta = read(folder/'manifest.json')
    jobs = meta['jobs']
    if len(jobs)%2 or not jobs: raise ValueError('편성 수 오류')
    size=6 if meta['mode']=='1v1' else 72
    if jobs!=schedule(meta['mode'],len(jobs)//size,jobs[0]['seed'],jobs[0]['limit'],meta['level']):
        raise ValueError('교대 편성 또는 시드 오류')
    groups, status, builds = defaultdict(list), Counter(), set()
    rows = []
    for i,j in enumerate(jobs):
        path = folder/f'{i:06}.json'
        try:
            r = read(path) if path.exists() else {'status':'missing'}
            state = validate(j,r,meta['scale'])
        except (ValueError,AttributeError,TypeError):
            r,state = {},'invalid'
        status[state]+=1
        if state=='ok': builds.add((r['build'],r['unity']))
        rows.append(r if state=='ok' else None)
    for i in range(0,len(jobs),2):
        j=jobs[i]
        groups[name(j,'left'),name(j,'right')].append(rows[i:i+2])
    complete = status['ok']==len(jobs) and len(builds)==1 and meta['exit']=='complete'
    summary=['# LINE TACTICS 밸런스 검증', '',
        '수집 상태 **'+('완료' if complete else '불완전 · 모든 판정 보류')+'**','',
        f"버전 {meta['revision']} · {meta['mode']} · {meta['level']} · 길목 ×{meta['scale']} · 게임 제한 {jobs[0]['limit']}초",
        f"계획 {len(jobs)}판 · 유효 {status['ok']} · 게임 시간 초과 {status['timeout']} · 실행 시간 초과 {status['wall']} · 오류 {status['error']} · 비정상 종료 {status['crash']} · 무효 {status['invalid']} · 미수집 {status['missing']}",
        f"빌드 식별자 및 Unity 버전 {sorted(builds)}", '',
        '## 상성별 결과', '',
        '|A / B|완전 쌍 / 계획|A 승–패|A 승률|A 좌 / 우 승률|동시 95% 구간|중앙 시간(초)|판정|',
        '|---|---:|---:|---:|---:|---:|---:|---|']
    details=[]
    side_scores=[]
    for (a,b),pairs in groups.items():
        good=[(l,r) for l,r in pairs if l and r]
        n=len(good)
        label=a+' / '+b
        if not n:
            summary.append(f'|{label}|0 / {len(pairs)}|—|—|—|—|—|보류|')
            continue
        left=sum(l['winner']=='left' for l,r in good)
        right=sum(r['winner']=='right' for l,r in good)
        side_scores.extend((int(l['winner']=='left')+int(r['winner']=='left'))/2 for l,r in good)
        p=(left+right)/(2*n)
        radius=math.sqrt(math.log(2*(len(groups)+1)/.05)/(2*n))
        lo,hi=max(0,p-radius),min(1,p+radius)
        verdict='보류'
        if complete and n>=30 and (not jobs[0]['team'] or n%4==0):
            verdict='A 우세' if lo>.55 else 'B 우세' if hi<.45 else '허용 범위 내' if lo>=.45 and hi<=.55 else '불확실'
        times=sorted(r['seconds'] for pair in good for r in pair)
        summary.append(f'|{label}|{n} / {len(pairs)}|{left+right}–{2*n-left-right}|{p:.1%}|{left/n:.1%} / {right/n:.1%}|{lo:.1%}–{hi:.1%}|{statistics.median(times):.1f}|{verdict}|')
        details.extend(['',f'### {label}', '', f'종료 시간 평균 {MEAN(times):.1f}초 · 90백분위 {times[math.ceil(.9*len(times))-1]:.1f}초','',
                        '|항목|A 평균|B 평균|','|---|---:|---:|'])
        hits=[r['firstDamage'] for pair in good for r in pair if r['firstDamage']>=0]
        details.append('첫 피해 기록 평균 '+(f'{MEAN(hits):.1f}초' if hits else '—')+f' ({len(hits)}/{2*n})')
        sides=[[s for l,r in good for s in (l[x],r[y])] for x,y in [('left','right'),('right','left')]]
        for key,title in zip(METRICS,LABELS):
            vals=[]
            for team in sides:
                v=[s[key] for s in team if s[key]>=0]
                vals.append((f'{MEAN(v):.2f}' if v else '—')+(f' ({len(v)}/{2*n})' if key=='firstOutpost' else ''))
            details.append('|'+title+'|'+'|'.join(vals)+'|')
        for title,team in zip(('A','B'),sides):
            plans=Counter((s['plan'],s.get('matePlan','')) for s in team)
            details.extend(['',title+' 종료 전략 집계 '+', '.join(f'{x} {y} ({count})' for (x,y),count in plans.most_common())])
    if side_scores:
        q=MEAN(side_scores)
        rad=math.sqrt(math.log(2*(len(groups)+1)/.05)/(2*len(side_scores)))
        summary+=['',f'좌측 승률 {q:.1%} · 동시 구간 {max(0,q-rad):.1%}–{min(1,q+rad):.1%} · 완전 쌍 {len(side_scores)}개']
    summary+=['','## 판정 기준과 한계','',
        '- 실제 Arena BOT, 무작위 전략, 30 프레임/게임 초 목표. 조합은 주 BOT + 팀원 순서. 동일 조합 미러전 제외.',
        '- 동일 시드로 좌우 교대. 양쪽 모두 유효한 쌍만 집계. 시간 초과는 무승부로 계산하지 않음. 하나라도 누락되면 전체 판정 보류.',
        '- 쌍별 점수 0, 0.5, 1의 평균. 독립 시드 가정하에 Hoeffding 구간을 상성 수와 좌측 승률에 Bonferroni 보정. 별도 실험 간 비교에는 추가 보정 필요.',
        '- 최소 30쌍, 팀전은 4가지 주력 차선 배치를 균등하게 요구. 45~55%를 임시 허용 범위로 설정. 구간 전체가 경계 안이나 밖일 때만 판정.',
        '- 첫 거점은 실제 건설한 판만 계산. 전투·자원 지표는 탐색용이며 인과관계를 입증하지 않음. BOT 결과를 인간 승률로 일반화하지 않음.',
        '- 같은 시드라도 Unity 물리 및 프레임 처리 순서로 결과가 달라질 수 있음. 임의 중간 종료나 유리한 결과만 선별한 재실험 금지.',
        '', '## 실패 및 누락 판 번호','']
    summary+=[' '.join(f'{i:06}' for i,r in enumerate(rows) if not r) or '없음']
    (folder/'report.md').write_text('\n'.join(summary+details)+'\n',encoding='utf8')
    return complete

def run(args):
    folder=args.out.resolve()
    folder.mkdir(parents=True,exist_ok=False)
    jobs=schedule(args.mode,args.pairs,args.seed,args.limit,args.level)
    exe=ROOT/'Builds'/'Balance'/args.scale/'Balance.exe'
    meta=dict(mode=args.mode,level=args.level,scale=float(args.scale),jobs=jobs,exit='running',
              revision='unverified',machine=platform.platform(),wall=args.wall,started=time.time())
    manifest=folder/'manifest.json'
    save(manifest,meta)
    try:
        def git(*params):
            return subprocess.check_output(['git',*params],cwd=ROOT,text=True).strip()
        meta['revision']=git('rev-parse','HEAD')
        meta['changes']=git('status','--porcelain','--','Assets','Packages','ProjectSettings')
        if meta['changes']: raise RuntimeError('실험 전 소스 변경을 커밋하거나 별도 작업본을 사용하세요.')
        subprocess.run([args.unity,'-batchmode','-quit','-projectPath',str(ROOT),
                        '-buildTarget','Win64','-executeMethod','BalanceBuild.Build',
                        '-logFile',str(folder/'build.log')],check=True,cwd=ROOT,
                       env=dict(os.environ,LT_SCALE=args.scale),timeout=args.build_timeout)
        if not exe.is_file(): raise RuntimeError('실험 빌드 없음')
        with exe.open('rb') as f: meta['exe_sha256']=hashlib.sha256(f.read()).hexdigest()
        save(manifest,meta)
        bad=0
        for i,j in enumerate(jobs):
            path=folder/f'{i:06}.json'
            log=path.with_suffix('.log')
            try:
                p=subprocess.run([str(exe),'-batchmode','-nographics','-logFile',str(log)],
                    cwd=exe.parent,timeout=args.wall,env=dict(os.environ,LT_JOB=json.dumps(j),LT_RESULT=str(path)))
                if p.returncode or not path.exists():
                    if path.exists(): path.rename(path.with_suffix('.partial'))
                    save(path,dict(status='crash',code=p.returncode))
            except subprocess.TimeoutExpired:
                if path.exists(): path.rename(path.with_suffix('.partial'))
                save(path,dict(status='wall'))
            try: state=validate(j,read(path),meta['scale'])
            except (ValueError,TypeError,AttributeError): state='invalid'
            print(f'{i+1}/{len(jobs)} {state}',flush=True)
            bad=bad+1 if state not in ('ok','timeout') else 0
            if bad>=3: raise RuntimeError('연속 오류 3건으로 중단. 개별 로그 확인')
        meta['exit']='complete'
    finally:
        meta['ended']=time.time()
        save(manifest,meta)
        print(folder/'report.md')
        ok=audit(folder)
    return 0 if ok else 2

def main():
    p=argparse.ArgumentParser()
    p.add_argument('out',type=Path)
    p.add_argument('--audit',action='store_true')
    p.add_argument('--unity',default=os.getenv('UNITY_EDITOR',r'C:\Program Files\Unity\Hub\Editor\6000.5.10f1\Editor\Unity.exe'))
    p.add_argument('--mode',choices=['1v1','2v2'],default='1v1')
    p.add_argument('--scale',choices=['1','1.5','2'],default='1.5')
    p.add_argument('--level',choices=['Easy','Normal','Hard'],default='Hard')
    p.add_argument('--pairs',type=int,default=1)
    p.add_argument('--seed',type=int,default=20261230)
    p.add_argument('--limit',type=int,default=1800)
    p.add_argument('--wall',type=int,default=900)
    p.add_argument('--build-timeout',type=int,default=3600)
    a=p.parse_args()
    if a.audit: return 0 if audit(a.out) else 2
    if not 1<=a.pairs<=10000 or not 0<a.seed<2146483647 or min(a.wall,a.limit,a.build_timeout)<1:
        p.error('invalid budget or seed')
    return run(a)

if __name__=='__main__': sys.exit(main())
