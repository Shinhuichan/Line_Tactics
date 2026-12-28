"""Exercise the actual stdio MCP route with a single mirrored pair."""
import asyncio
import json
import os
from pathlib import Path
import sys
from mcp import ClientSession, StdioServerParameters
from mcp.client.stdio import stdio_client


async def main():
    script = Path(__file__).resolve().with_name("lab.py")
    # Forward Windows profile, temporary directories and system paths to Unity/UPM.
    # Do not forward unrelated credentials from the parent shell.
    keys = """APPDATA LOCALAPPDATA PROGRAMDATA ALLUSERSPROFILE USERPROFILE PUBLIC
              HOMEDRIVE HOMEPATH USERNAME USERDOMAIN COMPUTERNAME TEMP TMP TMPDIR
              SYSTEMROOT SYSTEMDRIVE WINDIR PATH PATHEXT COMSPEC PROGRAMFILES
              PROGRAMFILES(X86) PROGRAMW6432 COMMONPROGRAMFILES COMMONPROGRAMFILES(X86)
              COMMONPROGRAMW6432 OS PROCESSOR_ARCHITECTURE NUMBER_OF_PROCESSORS""".split()
    env = {k: os.environ[k] for k in keys if k in os.environ}
    env["UNITY_EDITOR"] = os.environ["UNITY_EDITOR"]
    if os.name == "nt":
        for key in ("TEMP", "TMP", "LOCALAPPDATA", "APPDATA", "SYSTEMROOT"):
            if not env.get(key) or not Path(env[key]).is_dir():
                raise RuntimeError(f"Missing Windows directory: {key}")
    params = StdioServerParameters(command=sys.executable, args=[str(script), "--mcp"],
                                   env=env)
    async with stdio_client(params) as streams:
        async with ClientSession(*streams) as client:
            await client.initialize()

            async def call(name, **args):
                result = await client.call_tool(name, args)
                if result.isError:
                    raise RuntimeError(result.content[0].text)
                return result.content[0].text

            job = (await call("run_pair", seed=42, pairs=1, limit=600)).strip('"')
            print(script.parents[1] / "Library" / "LineTacticsLab" / job, flush=True)
            for _ in range(510):
                state = json.loads(await call("match_status", job=job))
                if state["state"] != "pending or interrupted":
                    print(json.dumps(state, ensure_ascii=False, indent=2))
                    return 0 if state["state"] == "passed" else 1
                await asyncio.sleep(5)
            raise TimeoutError(job)


if __name__ == "__main__":
    sys.exit(asyncio.run(main()))
