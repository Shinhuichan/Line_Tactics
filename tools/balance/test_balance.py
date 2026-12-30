import tempfile, unittest
from balance import *

def mock(j):
    def side(key,mate,lane):
        return dict(race=j[key],mate=j[mate],lane=j[lane],plan='fake',matePlan='fake',
                    **dict.fromkeys(METRICS,1))
    return dict(status='ok',build='fixture',unity='test',seed=j['seed'],level=j['level'],
                team=j['team'],scale=1.5,seconds=60,firstDamage=20,winner='left',
                left=side('left','mateLeft','lane'),right=side('right','mateRight','otherLane'))

class Test(unittest.TestCase):
    def test_schedule(self):
        for mode,n in [('1v1',24),('2v2',288)]:
            jobs=schedule(mode,4,42,500,'Hard')
            self.assertEqual(len(jobs),n)
            self.assertEqual(len(set(j['seed'] for j in jobs)),n//2)
            for a,b in zip(jobs[::2],jobs[1::2]):
                self.assertEqual((name(a,'left'),a['lane'],a['seed']),(name(b,'right'),b['otherLane'],b['seed']))
                self.assertEqual(validate(a,mock(a),1.5),'ok')
        self.assertEqual(len(set((j['lane'],j['otherLane']) for j in jobs[::72])),4)

    def test_invalid_results(self):
        j=schedule('2v2',1,2,100,'Hard')[0]
        for key,value in [('seed',0),('winner','tie'),('seconds',float('nan')),('scale',1),('level','Normal')]:
            self.assertEqual(validate(j,dict(mock(j),**{key:value}),1.5),'invalid')
        for key,value in [('mate','unknown'),('lane',2),('kills',-1),('plan','')]:
            r=mock(j)
            r['left'][key]=value
            self.assertEqual(validate(j,r,1.5),'invalid')

    def test_audit(self):
        with tempfile.TemporaryDirectory() as d:
            f=Path(d)
            jobs=schedule('1v1',1,10,100,'Hard')
            save(f/'manifest.json',dict(jobs=jobs,revision='fixture',mode='1v1',level='Hard',scale=1.5,exit='complete'))
            for i,j in enumerate(jobs): save(f/f'{i:06}.json',mock(j))
            self.assertTrue(audit(f))
            report=lambda:(f/'report.md').read_text(encoding='utf8')
            self.assertIn('100.0% / 0.0%',report())
            self.assertIn('보류|',report())
            save(f/'000001.json',dict(mock(jobs[1]),build='other'))
            self.assertFalse(audit(f))
            save(f/'000001.json',{'status':'timeout'})
            (f/'000002.json').write_text('{')
            (f/'000003.json').unlink()
            self.assertFalse(audit(f))
            self.assertIn('완전 쌍 1개',report())
            self.assertIn('000001 000002 000003',report())

    def test_compare(self):
        from compare import compare
        with tempfile.TemporaryDirectory() as d:
            a,b=Path(d)/'a',Path(d)/'b'
            jobs=schedule('1v1',1,10,100,'Hard')
            for f,scale in [(a,1),(b,1.5)]:
                f.mkdir()
                save(f/'manifest.json',dict(jobs=jobs,revision='fixture',mode='1v1',level='Hard',scale=scale,exit='complete'))
                for i,j in enumerate(jobs): save(f/f'{i:06}.json',dict(mock(j),scale=scale))
            self.assertIn('+0.0%p',compare(a,b).read_text(encoding='utf8'))
            (b/'000002.json').unlink()
            with self.assertRaises(ValueError): compare(a,b)
            self.assertIn('비교 보류',(b/'comparison.md').read_text(encoding='utf8'))

    def test_runner(self):
        import balance
        from unittest.mock import patch
        from types import SimpleNamespace
        def fake(cmd,**kw):
            if '-executeMethod' in cmd: return
            env=kw['env']
            save(Path(env['LT_RESULT']),mock(json.loads(env['LT_JOB'])))
            return SimpleNamespace(returncode=0)
        with tempfile.TemporaryDirectory() as d, patch.object(balance,'ROOT',Path(d)), patch.object(subprocess,'check_output',return_value=''), patch.object(subprocess,'run',side_effect=fake):
            exe=Path(d)/'Builds/Balance/1.5/Balance.exe'
            exe.parent.mkdir(parents=True)
            exe.touch()
            args=SimpleNamespace(out=Path(d)/'results',scale='1.5',seed=1,level='Hard',pairs=1,limit=100,wall=90,unity='fake',mode='1v1',build_timeout=100)
            self.assertEqual(run(args),0)
            self.assertIn('유효 6',(args.out/'report.md').read_text(encoding='utf8'))
            args.out=Path(d)/'fail'
            with patch.object(subprocess,'run',side_effect=RuntimeError('build')):
                with self.assertRaises(RuntimeError): run(args)
            self.assertIn('미수집 6',(args.out/'report.md').read_text(encoding='utf8'))

if __name__=='__main__': unittest.main()
