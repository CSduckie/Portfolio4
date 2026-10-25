import asyncio
import json
import pathlib
import sys

from mcp import ClientSession
from mcp.client.streamable_http import streamable_http_client

ROOT = pathlib.Path(__file__).parent

async def main():
    mode = sys.argv[1]
    async with streamable_http_client('http://127.0.0.1:8080/mcp') as (reader, writer, _):
        async with ClientSession(reader, writer) as session:
            await session.initialize()
            if mode == 'discover':
                tools = await session.list_tools()
                resources = await session.list_resources()
                data = {'tools': tools.model_dump(mode='json'), 'resources': resources.model_dump(mode='json')}
                (ROOT / 'MCP_Discovery.json').write_text(json.dumps(data, ensure_ascii=False, indent=2), encoding='utf-8')
                result = {'tools': [t.name for t in tools.tools], 'resources': [str(r.uri) for r in resources.resources]}
            elif mode == 'resource':
                result = (await session.read_resource(sys.argv[2])).model_dump(mode='json')
            elif mode == 'tool':
                args = json.loads(pathlib.Path(sys.argv[3]).read_text(encoding='utf-8-sig'))
                result = (await session.call_tool(sys.argv[2], args)).model_dump(mode='json')
            elif mode == 'code':
                code = pathlib.Path(sys.argv[2]).read_text(encoding='utf-8-sig')
                result = (await session.call_tool('execute_code', {'action': 'execute', 'code': code})).model_dump(mode='json')
            else:
                raise ValueError(mode)
            if len(sys.argv) > (4 if mode == 'tool' else 3):
                path = pathlib.Path(sys.argv[4 if mode == 'tool' else 3])
                path.write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding='utf-8')
            display = result.get('structuredContent') or result
            blocks = result.get('contents') or result.get('content')
            if blocks and len(blocks) == 1 and blocks[0].get('text'):
                try:
                    display = json.loads(blocks[0]['text'])
                except (ValueError, TypeError):
                    pass
            print(json.dumps(display, ensure_ascii=False))

if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    asyncio.run(main())
