"""Resume the existing source and its installed MCP connection; no model edits."""
import bpy
def resume_mcp():
 server=getattr(bpy.types,'blendermcp_server',None)
 if not server or not getattr(server,'running',False):
  bpy.ops.blendermcp.start_server()
 return None
bpy.app.timers.register(resume_mcp,first_interval=2)
