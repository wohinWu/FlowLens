extends RefCounted
const Book = preload("res://fieldbook.gd")

var failures := 0

func check(condition: bool, description: String):
	if not condition:
		push_error(description)
		failures += 1

func preview(app, title: String):
	if DisplayServer.get_name() == "headless":
		return
	await app.get_tree().process_frame
	await app.get_tree().process_frame
	await RenderingServer.frame_post_draw
	var img: Image = app.get_viewport().get_texture().get_image()
	check(img.save_png(ProjectSettings.globalize_path("res://.local/"+title+".png")) == OK,title)
	await app.get_tree().process_frame

func mouse(app, pos: Vector2, down: bool, key := MOUSE_BUTTON_LEFT):
	var e := InputEventMouseButton.new()
	e.position = pos
	e.global_position = pos
	e.button_index = key
	e.button_mask = MOUSE_BUTTON_MASK_LEFT if down and key == MOUSE_BUTTON_LEFT else 0
	e.pressed = down
	app.get_viewport().push_input(e,true)

func click(app, pos: Vector2):
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	app.get_viewport().push_input(motion,true)
	mouse(app,pos,true)
	mouse(app,pos,false)

func run(app):
	await preview(app,"perch")
	click(app,Vector2(150,154))
	check(app.mode=="camera","mouse did not open camera")
	if app.mode!="camera":
		app.get_tree().quit(1)
		return
	check(app.shutter.disabled,"camera should start out of focus")
	await preview(app,"camera")
	var mid := Vector2(260,258)
	mouse(app,mid,true)
	var motion := InputEventMouseMotion.new()
	motion.position = mid+(Vector2(-31,-6)-app.lens.pan)*470./600.
	motion.button_mask = MOUSE_BUTTON_MASK_LEFT
	app.get_viewport().push_input(motion,true)
	mouse(app,motion.position,false)
	check(app.lens.aimed(),"mouse pan")
	for i in 22:
		if app.lens.sharp: break
		mouse(app,mid,true,MOUSE_BUTTON_WHEEL_UP)
		mouse(app,mid,false,MOUSE_BUTTON_WHEEL_UP)
	check(not app.shutter.disabled,"shutter disabled after composing")
	await preview(app,"focused")
	# Native hover depends on the user's physical cursor. Leave it alone.
	if DisplayServer.get_name() == "headless":
		click(app,Vector2(400,528))
	else:
		app.shutter.pressed.emit()
	check(app.mode=="report","shutter click")
	if app.mode!="report":
		app.get_tree().quit(1)
		return
	app.retake()
	app.lens.adjust(Vector2(-31,-6))
	app.dial.value = round(app.lens.target)
	app.snap()
	await preview(app,"report")
	if DisplayServer.get_name() == "headless":
		click(app,Vector2(512,370))
	else:
		for node in app.page.get_children():
			if node is Button and node.text.begins_with("贴入"):
				node.pressed.emit()
				break
	check(app.mode=="book","journal click")
	await preview(app,"journal")
	check(app.project.waiting.is_empty() and app.book.achieved()[0],"retaken shot or achievement missing")
	app.atlas()
	await preview(app,"atlas")
	var restored := Book.new(app.book.path)
	check(restored.notes().size() == 1 and restored.project.waiting.is_empty(),"save / restore")
	var folder: String = app.book.path + "-fixture"
	var path := str(folder) + "/.flowlens/threads/demo/"
	DirAccess.make_dir_recursive_absolute(path)
	var f := FileAccess.open(path+"progress.json",FileAccess.WRITE)
	f.store_string('{"attention_events":[{"event_id":"one","title":"已提交","next_action":"回顾"}]}')
	f.close()
	restored.link(folder)
	var survey := Book.observe(folder,null)
	restored.apply(restored.project,survey)
	restored.apply(restored.project,survey)
	check(restored.project.waiting.size()==1 and restored.project.notes.is_empty(),"project isolation / deduplication")
	restored.data.habitat = 1
	check(restored.discovery(restored.project.waiting.front())>=3,"habitat selection")
	app.book.link(folder)
	app.journal()
	app.testing = false
	app.timer = 0.
	await app.get_tree().process_frame
	for i in 20:
		await app.get_tree().process_frame
		if app.project.waiting.size() == 1: break
	check(app.project.waiting.size() == 1,"background observation")
	app.testing = true
	app.queue_page()
	await preview(app,"queue")
	app.begin(app.project.waiting.front())
	app.home()
	check(app.project.waiting.size() == 1,"closing view lost pending work")
	app.habitat()
	await preview(app,"places")
	app.menu()
	app.queue_page()
	app.home()
	if DirAccess.dir_exists_absolute(ProjectSettings.globalize_path("res://../.git")):
		var git := Book.observe(ProjectSettings.globalize_path("res://.."),null)
		check(git.head != null and git.items.size()>=1,"Git link")
		check(Book.observe(ProjectSettings.globalize_path("res://.."),git.head).items.is_empty(),"Git cursor")
	print("PERCH CHECK: ",failures," failures")
	app.get_tree().quit(1 if failures else 0)
