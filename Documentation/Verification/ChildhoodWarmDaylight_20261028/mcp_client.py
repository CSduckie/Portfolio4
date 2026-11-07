"""Small stdlib MCP client for the existing local Unity MCP HTTP server."""
import json
import pathlib
import sys
import urllib.request

BASE = 'http://127.0.0.1:8080/mcp'
SESSION = None
SEQUENCE = 0

def rpc(method, params=None, notify=False):
    global SESSION, SEQUENCE
    SEQUENCE += 1
    body = {'jsonrpc': '2.0', 'method': method}
    if not notify:
        body['id'] = SEQUENCE
    if params is not None:
        body['params'] = params
    headers = {'Content-Type': 'application/json', 'Accept': 'application/json, text/event-stream'}
    if SESSION:
        headers['Mcp-Session-Id'] = SESSION
        headers['MCP-Protocol-Version'] = '2024-11-05'
    request = urllib.request.Request(BASE, data=json.dumps(body).encode(), headers=headers)
    with urllib.request.urlopen(request, timeout=55) as response:
        SESSION = response.headers.get('Mcp-Session-Id', SESSION)
        raw = response.read().decode()
    if not raw.strip():
        return {}
    if raw.lstrip().startswith('{'):
        return json.loads(raw)
    for line in raw.splitlines():
        if line.startswith('data: '):
            result = json.loads(line[6:])
            if result.get('id') == body.get('id'):
                return result
    raise RuntimeError(raw[:1000])

def main():
    rpc('initialize', {'protocolVersion':'2024-11-05','capabilities':{},'clientInfo':{'name':'CodexChildhoodLighting','version':'1.0'}})
    rpc('notifications/initialized', notify=True)
    mode = sys.argv[1]
    if mode == 'discover':
        result = {'tools':rpc('tools/list'), 'resources':rpc('resources/list')}
    elif mode == 'resource':
        result = rpc('resources/read', {'uri':sys.argv[2]})
    elif mode == 'tool':
        result = rpc('tools/call', {'name':sys.argv[2], 'arguments':json.loads(pathlib.Path(sys.argv[3]).read_text(encoding='utf-8-sig'))})
    elif mode == 'code':
        result = rpc('tools/call', {'name':'execute_code', 'arguments':{'action':'execute','code':pathlib.Path(sys.argv[2]).read_text(encoding='utf-8-sig')}})
    else:
        raise ValueError(mode)
    if isinstance(result.get('result'), dict) and 'content' in result['result']:
        result['result']['content'] = [b if b.get('type') != 'image' else {'type':'image','mimeType':b.get('mimeType'),'omitted':True} for b in result['result']['content']]
    print(json.dumps(result, ensure_ascii=False))

if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8')
    main()
