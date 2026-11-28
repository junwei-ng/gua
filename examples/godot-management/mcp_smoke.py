"""Run from any directory after building the example. Requires Python 3.11+ and Bun."""
import asyncio
import json
import os
from pathlib import Path
import socket
import tempfile

PROJECT = Path(__file__).resolve().parent
CLI = PROJECT.parents[1] / "packages/mcp/src/cli.ts"


async def main():
    with socket.socket() as reservation:
        reservation.bind(("127.0.0.1", 0))
        port = reservation.getsockname()[1]
    env = dict(os.environ, GUA_BRIDGE_PORT=str(port), GUA_BRIDGE_URL=f"ws://127.0.0.1:{port}")
    errors = tempfile.TemporaryFile()
    engine = await asyncio.create_subprocess_exec(
        env["GODOT_EXECUTABLE"], "--headless", "--path", str(PROJECT),
        env=env, stdout=asyncio.subprocess.PIPE, stderr=errors)
    server = None
    try:
        async with asyncio.timeout(30):
            while line := await engine.stdout.readline():
                if f"Desk ready on {port}" in line.decode():
                    break
            else:
                raise RuntimeError("Desk exited before bridge startup")
            server = await asyncio.create_subprocess_exec(
                "bun", str(CLI), "mcp", env=env, stdin=asyncio.subprocess.PIPE,
                stdout=asyncio.subprocess.PIPE)
            sequence = 0

            async def call(name, **arguments):
                nonlocal sequence
                sequence += 1
                message = dict(jsonrpc="2.0", id=sequence, method="tools/call",
                               params=dict(name=name, arguments=arguments))
                server.stdin.write(json.dumps(message).encode() + b"\n")
                await server.stdin.drain()
                reply = json.loads(await server.stdout.readline())
                assert reply["id"] == sequence and "error" not in reply, reply
                result = reply["result"]
                assert not result.get("isError"), result
                return json.loads(result["content"][0]["text"])

            tree = await call("get_ui_tree")
            assert tree["screen"] == "desk"
            assert any(n["id"] == "assign-2" for n in tree["nodes"])
            world = await call("get_world_object_tree")
            assert [o["id"] for o in world["objects"]] == ["warehouse"]
            await call("press_game_input_action", actionId="revise_queue")
            while True:
                nodes = (await call("get_ui_tree"))["nodes"]
                if any(n["id"] == "status" and n.get("text") == "5,4,3,2,6" for n in nodes):
                    break
                await asyncio.sleep(0.025)
            ids = [n["id"] for n in nodes]
            assert "assign-6" in ids and "assign-1" not in ids
            click = await call("click_node", nodeId="quit")
            assert click["completion"]["succeeded"] and click["requestId"] == click["completion"]["requestId"]
            assert await engine.wait() == 0
            errors.seek(0)
            diagnostics = errors.read().decode()
            assert "ERROR:" not in diagnostics, diagnostics
            print("Desk MCP passed: inspected world and UI, revised queue, closed application.")
    finally:
        for process in (server, engine):
            if process and process.returncode is None:
                process.kill()
                await process.wait()
        errors.close()


if __name__ == "__main__":
    asyncio.run(main())
