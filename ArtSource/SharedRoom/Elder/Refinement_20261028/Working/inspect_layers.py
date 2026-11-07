import bpy,json
s=bpy.context.scene
print('LAYERS',[(l.name,[o.name for o in l.objects][:3],len(l.objects)) for l in s.view_layers])
for n in ('Wall_East','Wall_North','Elder_TemplateShell','MOL_SharedRoom_Root','MOL_ElderRoom_Root'):
 o=s.objects.get(n)
 if o:print(n,'parent',o.parent.name if o.parent else None,'world',[list(r) for r in o.matrix_world],'collections',[(c.name,c.hide_viewport,c.hide_render) for c in o.users_collection],'hide',o.hide_viewport,o.hide_get())
