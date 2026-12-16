extends Control

const Book = preload("res://fieldbook.gd")
const Lens = preload("res://lens.gd")
const PINE = "29483d"
const PAPER = "fff1d1"
const GOLD = "f2cc73"
const SAND = "e3d2a2"
const GREY = "726246"
const RUST = "995335"
const HOME = Vector2i(300,308)
const CAMERA = Vector2i(520,610)
const SPREAD = Vector2i(804,494)
var book: Book
var page: Control
var lens: Lens
var overlay: Control
var hint: Label
var shutter: Button
var dial: HSlider
var subject: Dictionary
var project: Dictionary:
	get: return book.project
var mode := ""
var anchor := Vector2i.ZERO
var pressed := false
var moved := false
var start := Vector2.ZERO
var press_pan := Vector2.ZERO
var timer := 0.0
var worker := Thread.new()
var checking := -1
var scan_index := 1
var alerts := {}
var testing := false
var folder_dialog: FileDialog
var last_hover := false

func _ready():
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	testing = "--check" in OS.get_cmdline_user_args()
	get_window().transparent_bg = true
	get_window().transparent = true
	get_window().borderless = true
	var family := SystemFont.new()
	family.font_names = PackedStringArray(["Microsoft YaHei UI", "PingFang SC", "Noto Sans CJK SC", "Arial Unicode MS"])
	theme = Theme.new()
	theme.default_font = family
	theme.default_font_size = 14
	if testing:
		DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path("res://.local"))
	book = Book.new(ProjectSettings.globalize_path("res://.local/test-%d.json" % Time.get_ticks_usec()) if testing else "user://journal.json")
	get_window().always_on_top = book.data.pin and not testing
	var a := area()
	anchor = a.end - HOME - Vector2i(25,24)
	if book.data.has("pos"):
		anchor = Vector2i(book.data.pos[0],book.data.pos[1])
	home()
	if testing:
		call_deferred("smoke")

func area() -> Rect2i:
	if DisplayServer.get_name() == "headless":
		return Rect2i(0,0,1280,800)
	return DisplayServer.screen_get_usable_rect(get_window().current_screen)

func persist():
	if not book.save():
		OS.alert("无法保存巢记，请检查本地存储空间。\n" + OS.get_user_data_dir(),"栖点")

func _exit_tree():
	if worker.is_started():
		worker.wait_to_finish()

func _process(delta):
	if testing:
		return
	if mode == "home":
		var hover := Rect2i(get_window().position,HOME).has_point(DisplayServer.mouse_get_position())
		if hover != last_hover:
			set_hover(hover)
	if checking >= 0 and not worker.is_alive():
		var result: Dictionary = worker.wait_to_finish()
		var index := checking
		checking = -1
		var p: Dictionary = book.data.projects[index]
		var changed := book.apply(p,result)
		var error_changed: bool = alerts.get(index,"") != result.problem
		alerts[index] = result.problem
		if changed:
			persist()
		if (changed or error_changed) and book.data.selected == index and not pressed:
			if mode == "home":
				home()
			elif mode == "queue":
				queue_page(queue_index)
			elif mode == "book":
				queue_button.text = "待发现  %d   →" % project.waiting.size()
				status.text = project_status()
	timer -= delta
	if timer <= 0 and checking < 0:
		if scan_index < book.data.projects.size():
			var p: Dictionary = book.data.projects[scan_index]
			var path: String = p.path
			var previous = p.head
			if worker.start(func(): return Book.observe(path, previous)) == OK:
				checking = scan_index
			scan_index += 1
		else:
			timer = 15.0
			scan_index = 1

func screen(state: String, dimensions: Vector2i):
	mode = state
	pressed = false
	if is_instance_valid(page):
		remove_child(page)
		page.queue_free()
	page = Control.new()
	page.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(page)
	page.size = dimensions
	size = dimensions
	var win := get_window()
	win.size = dimensions
	var rect := area()
	var target := anchor + (HOME - dimensions) / 2
	win.position = target.clamp(rect.position, (rect.end - dimensions).max(rect.position))
	Engine.max_fps = 15 if state == "home" else 45
	if not testing:
		win.mouse_passthrough_polygon = PackedVector2Array()

func place(child: Control, x, y, w, h, parent: Control = null):
	(parent if parent else page).add_child(child)
	child.position = Vector2(x,y)
	child.size = Vector2(w,h)
	child.pivot_offset = child.size/2.

func style(color: String, radius: int) -> StyleBoxFlat:
	var s := StyleBoxFlat.new()
	s.bg_color = Color(color)
	s.set_corner_radius_all(radius)
	return s

func box(x,y,w,h,color,radius=0,parent: Control=null) -> Panel:
	var item := Panel.new()
	item.mouse_filter = Control.MOUSE_FILTER_IGNORE
	item.add_theme_stylebox_override("panel",style(color,radius))
	place(item,x,y,w,h,parent)
	return item

func label(text,x,y,w,h,points=14,color=PINE,center=false,parent: Control=null) -> Label:
	var item := Label.new()
	item.text = str(text)
	item.mouse_filter = Control.MOUSE_FILTER_IGNORE
	item.clip_text = true
	item.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	item.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
	item.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER if center else HORIZONTAL_ALIGNMENT_LEFT
	item.add_theme_color_override("font_color", Color(color))
	item.add_theme_font_size_override("font_size",points)
	item.add_theme_constant_override("line_spacing",2)
	place(item,x,y,w,h,parent)
	return item

func button(text,x,y,w,h,fn: Callable,bg=PINE,fg=PAPER,radius=7,parent: Control=null) -> Button:
	var b := Button.new()
	b.text = text
	b.focus_mode = Control.FOCUS_NONE
	b.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	for state in ["normal","hover","pressed","disabled"]:
		var s := style(bg,radius)
		if state == "hover":
			s.bg_color = s.bg_color.lightened(.11)
		if state == "pressed":
			s.bg_color = s.bg_color.darkened(.12)
		if state == "disabled":
			s.bg_color = Color("cbbf9d")
		b.add_theme_stylebox_override(state,s)
	for prop in ["font_color","font_hover_color","font_pressed_color"]:
		b.add_theme_color_override(prop,Color(fg))
	b.add_theme_color_override("font_disabled_color",Color(GREY))
	b.pressed.connect(fn)
	place(b,x,y,w,h,parent)
	return b

func set_hover(on: bool):
	last_hover = on
	overlay.visible = on
	lens.hover = on
	lens.rim.queue_redraw()
	if not testing:
		var poly := PackedVector2Array()
		if not on:
			for i in 64:
				poly.append(Vector2(150,154)+Vector2.from_angle(i*TAU/64)*116)
		get_window().mouse_passthrough_polygon = poly

func home():
	screen("home",HOME)
	var waiting: bool = not project.waiting.is_empty()
	var id := int(book.data.habitat)*3
	if waiting:
		var pending: Dictionary = project.waiting.front()
		var first := int(pending.bird) < 0
		id = book.discovery(pending)
		if first:
			persist()
	else:
		for entry in book.notes():
			if int(int(entry.bird)/3) == int(book.data.habitat):
				id = int(entry.bird)
	lens = Lens.new()
	lens.setup(id,"home")
	lens.waiting = waiting
	place(lens,34,38,232,232)
	overlay = Control.new()
	overlay.mouse_filter = Control.MOUSE_FILTER_IGNORE
	place(overlay,0,0,300,308)
	var caption := str(Book.PLACES[int(id/3)])+"   ·   "+str(project.name)
	if waiting:
		caption = "新发现   ·   " + project.waiting.front().source
	if alerts.get(int(book.data.selected),""):
		caption = alerts[int(book.data.selected)]
	box(45,11,210,35,GOLD,9,overlay)
	label(caption,52,17,196,24,14,PINE,true,overlay)
	button("巢记",229,68,48,43,journal,GOLD,PINE,23,overlay)
	button("生境",243,126,48,43,habitat,PAPER,PINE,23,overlay)
	button("···",230,184,48,43,menu,PAPER,PINE,23,overlay)
	box(26,256,248,34,PINE,18,overlay)
	label("点击取景   /   拖动移动   /   右键更多",30,263,240,22,13,PAPER,true,overlay)
	set_hover(testing or Rect2i(get_window().position,HOME).has_point(DisplayServer.mouse_get_position()))

func menu():
	screen("menu",Vector2i(308,378))
	sheet(10,10,288,351)
	label("栖点   /   FlowLens",32,27,250,35,19)
	button("手动拍摄",30,77,118,41,func(): begin({}))
	button("关联项目",158,77,118,41,link_folder)
	button("巢记",30,130,118,41,journal,SAND,PINE)
	button("图鉴",158,130,118,41,atlas,SAND,PINE)
	button("取消置顶" if book.data.pin else "保持置顶",30,183,118,41,toggle_pin,SAND,PINE)
	button("切换生境",158,183,118,41,habitat,SAND,PINE)
	button("最小化",30,236,118,41,minimize,SAND,PINE)
	button("退出栖点",158,236,118,41,get_tree().quit,"aa5943",PAPER)
	button("回到望远镜",30,296,246,41,home)

func toggle_pin():
	book.data.pin = not book.data.pin
	get_window().always_on_top = book.data.pin
	persist()
	home()

func minimize():
	home()
	get_window().mode = Window.MODE_MINIMIZED

func habitat():
	screen("habitat",Vector2i(442,296))
	sheet(10,10,422,271)
	label("下次去哪儿？",35,30,266,35,21)
	button("收起",344,29,66,32,home,SAND,PINE)
	for i in 2:
		var pic := Lens.new()
		pic.setup(i*3,"photo")
		place(pic,36+i*191,83,178,121)
		button(("✓  " if book.data.habitat == i else "") + Book.PLACES[i],36+i*191,212,178,41,choose.bind(i))
	label("已发现的鸟会留在原地等你。",36,58,296,24,12,GREY)

func choose(id: int):
	book.data.habitat = id
	persist()
	home()

func _unhandled_input(e):
	if e is InputEventKey and e.pressed:
		if e.keycode == KEY_ESCAPE:
			if mode == "home": minimize()
			else: home()
		elif mode == "home" and e.keycode == KEY_J:
			journal()
		elif mode == "camera":
			if e.keycode in [KEY_ENTER,KEY_KP_ENTER]:
				snap()
			var dirs := {KEY_LEFT:Vector2.LEFT,KEY_RIGHT:Vector2.RIGHT,KEY_UP:Vector2.UP,KEY_DOWN:Vector2.DOWN}
			if dirs.has(e.keycode):
				lens.adjust(lens.pan+dirs[e.keycode]*12)
				guide()
	if mode not in ["home","camera"]:
		return
	if e is InputEventMouseButton:
		if e.button_index == MOUSE_BUTTON_RIGHT and e.pressed and mode == "home":
			menu()
			return
		if mode == "camera" and e.pressed and e.button_index in [MOUSE_BUTTON_WHEEL_UP,MOUSE_BUTTON_WHEEL_DOWN]:
			dial.value += 4 if e.button_index == MOUSE_BUTTON_WHEEL_UP else -4
		if e.button_index == MOUSE_BUTTON_LEFT:
			if e.pressed and e.position.distance_to(lens.position+lens.size*.5) < lens.size.x*.5:
				start = e.position
				press_pan = lens.pan
				pressed = true
				moved = false
			elif not e.pressed and pressed:
				pressed = false
				if mode == "home":
					if not moved:
						begin(project.waiting.front() if project.waiting else {})
					else:
						anchor = get_window().position
						book.data.pos = [anchor.x,anchor.y]
						persist()
	if e is InputEventMouseMotion and pressed:
		if mode == "home" and (moved or e.position.distance_to(start)>4):
			moved = true
			get_window().position += Vector2i(e.position-start)
		elif mode == "camera":
			lens.adjust(press_pan + (e.position-start)*600./lens.size.x)
			guide()

func begin(entry: Dictionary):
	subject = entry if entry else Book.event(str(Time.get_ticks_usec()),"手动记录","","")
	book.discovery(subject)
	persist()
	camera(Vector2([-146,116].pick_random(),[-93,96].pick_random()),randf_range(37,91),9)

func camera(offset: Vector2, target: float, value: float):
	screen("camera",CAMERA)
	lens = Lens.new()
	lens.target = target
	lens.focus = value
	lens.setup(int(subject.bird),"camera",offset)
	place(lens,25,23,470,470)
	box(125,6,270,40,GOLD,9)
	label(Book.PLACES[int(int(subject.bird)/3)]+"    /    "+subject.source,135,14,250,25,15,PINE,true)
	button("×",451,56,38,38,home,"4d4030",PAPER,21)
	button("巢记",433,405,68,36,journal,GOLD,PINE,17)
	sheet(50,470,420,122)
	hint = label("",72,482,282,26,15)
	dial = HSlider.new()
	dial.min_value = 0
	dial.max_value = 100
	dial.step = 1
	dial.value = value
	dial.focus_mode = Control.FOCUS_NONE
	for key in ["slider","grabber_area","grabber_area_highlight"]:
		var track := style("bbae88" if key == "slider" else PINE,4)
		track.set_content_margin_all(3)
		dial.add_theme_stylebox_override(key,track)
	place(dial,99,518,208,25)
	label("近",71,518,26,22,13,GREY)
	label("远",318,518,26,22,13,GREY)
	label("拖动取景   ·   滚轮或滑杆调焦   ·   回车拍摄",72,555,282,22,12,GREY)
	shutter = button("快门",362,491,76,76,snap,PINE,PAPER,38)
	dial.value_changed.connect(dial_changed)
	guide()

func dial_changed(value):
	lens.focus = value
	lens.refresh()
	guide()

func guide():
	shutter.disabled = not (lens.aimed() and lens.sharp)
	if not lens.aimed():
		hint.text = "将鸟的身体拖到镜头中心"
	elif not lens.sharp:
		hint.text = "取景就绪，向远处调焦  →" if lens.focus < lens.target else "取景就绪，向近处调焦  ←"
	else:
		hint.text = "已合焦，可以按下快门"

func snap():
	if not shutter.disabled:
		report(lens.pan)

func sheet(x,y,w,h):
	box(x-1,y+5,w+2,h,"794f2a",11)
	box(x,y,w,h,"f4e7c0",10)

func photo(note: Dictionary, offset: Vector2, x,y,w, angle: float):
	var id := int(note.bird)
	var h: float = w*.87+30
	var frame := Control.new()
	frame.mouse_filter = Control.MOUSE_FILTER_IGNORE
	place(frame,x,y,w,h)
	frame.rotation_degrees = angle
	box(2,4,w,h,"46311d4f",0,frame)
	box(0,0,w,h,"fffdf0",0,frame)
	var img := Lens.new()
	img.setup(id,"photo",offset)
	place(img,7,7,w-14,(w-14)*384./440.,frame)
	label(Book.BIRDS[id],0,h-29,w,24,15,PINE,true,frame)
	box(x+w*.26,y-8,w*.45,21,"ceb674bc").rotation_degrees = -angle

func entry(value: String,x,y,w,h) -> TextEdit:
	var editor := TextEdit.new()
	editor.text = value
	editor.wrap_mode = TextEdit.LINE_WRAPPING_BOUNDARY
	editor.add_theme_color_override("font_color",Color(PINE))
	editor.add_theme_color_override("caret_color",Color(PINE))
	var paper := style("fff9e6",3)
	paper.set_content_margin_all(6)
	editor.add_theme_stylebox_override("normal",paper)
	place(editor,x,y,w,h)
	return editor

var title_field: TextEdit
var next_field: TextEdit
var source_line: Label
var capture_pan: Vector2

func report(offset: Vector2):
	screen("report",Vector2i(664,446))
	capture_pan = offset
	sheet(16,23,624,394)
	for i in 9:
		box(31,91+30*i,594,1,"a199705a")
	label("观 察 手 记",47,43,190,39,24)
	label("S I G H T I N G    /    "+Time.get_date_string_from_system(),260,54,280,24,13,GREY)
	button("×",592,39,32,32,home,SAND,PINE,18)
	photo(subject,offset,48,128,213,-5)
	var known := book.notes().any(func(n): return n.bird == subject.bird)
	var caption: String = Book.PLACES[int(int(subject.bird)/3)] + ("  ·  再次相遇" if known else "  ·  首次发现")
	label(caption,32,363,237,25,14,PINE,true)
	label("值得记住的进展",292,102,245,23)
	title_field = entry(subject.title,291,128,314,79)
	title_field.placeholder_text = "做到了哪里？"
	label("下次从这里继续",292,215,212,23)
	next_field = entry(subject.next,291,241,314,61)
	next_field.placeholder_text = "给下次回来的自己留一句话"
	source_line = label(project.name+"   /   "+subject.source,291,311,315,23,12,GREY)
	source_line.mouse_filter = Control.MOUSE_FILTER_PASS
	source_line.tooltip_text = subject.get("evidence","")
	button("重拍",288,353,70,39,retake,SAND,PINE)
	button("略过",365,353,70,39,dismiss.bind(subject),SAND,PINE)
	button("贴入巢记   ↗",446,350,162,43,collect)

func retake():
	var draft := subject.duplicate()
	draft.title = title_field.text
	draft.next = next_field.text
	subject = draft
	camera(Vector2(-135,90),randf_range(37,91),9)

func remove_pending(item: Dictionary):
	project.waiting = project.waiting.filter(func(n): return n.id != item.id)

func dismiss(item: Dictionary):
	remove_pending(item)
	persist()
	home()

func collect():
	if title_field.text.strip_edges().is_empty():
		source_line.text = "先写下一句想记住的事"
		title_field.grab_focus()
		return
	var before := book.achieved()
	subject.title = title_field.text.strip_edges()
	subject.next = next_field.text.strip_edges()
	remove_pending(subject)
	book.collect(subject,capture_pan)
	persist()
	var badges := book.achieved()
	var fresh := PackedStringArray()
	for i in badges.size():
		if badges[i] and not before[i]:
			fresh.append(Book.BADGES[i])
	journal(-1,"照片已贴入巢记" if fresh.is_empty() else "新成就  ·  "+" · ".join(fresh))

func binding(title):
	screen("book",SPREAD)
	box(15,28,762,450,"634027",21)
	box(14,22,762,450,"895b33",21)
	for i in 82:
		for y in [31,461]:
			box(31+i*9,y,5,1,"e4b976")
	sheet(32,40,361,411)
	sheet(397,40,361,411)
	box(391,44,8,402,"5137254c",3)
	for j in 6:
		var y := 87+j*64
		for x in [375,413]:
			box(x-6,y-5,12,13,"704e34",6)
		box(373,y-4,43,8,"514133",4)
		box(376,y-3,37,2,"9a8263",1)
	box(282,9,224,43,"765035",6)
	box(282,5,224,43,GOLD,6)
	label(title,284,13,220,31,18,PINE,true)
	button("收起",717,54,78,34,home,"aa5943","fff4d3",2).rotation_degrees = 5
	button("巢记",727,99,68,33,journal,"adc567",PINE,2).rotation_degrees = 4
	button("图鉴",729,145,66,33,atlas,"d9a451",PINE,2).rotation_degrees = -3

func link_folder():
	folder_dialog = FileDialog.new()
	folder_dialog.title = "关联项目 · 只读取 Git 提交和 .flowlens 进展"
	folder_dialog.file_mode = FileDialog.FILE_MODE_OPEN_DIR
	folder_dialog.access = FileDialog.ACCESS_FILESYSTEM
	folder_dialog.use_native_dialog = true
	folder_dialog.dir_selected.connect(link)
	folder_dialog.canceled.connect(folder_dialog.queue_free)
	add_child(folder_dialog)
	folder_dialog.popup_centered_ratio(.7)

func link(path: String):
	folder_dialog.queue_free()
	book.link(path)
	persist()
	scan_index = int(book.data.selected)
	timer = 0
	journal(-1,"已关联，后台将自动观察")

func pick_project(index: int):
	book.data.selected = index
	persist()
	journal()

func project_status() -> String:
	var issue: String = alerts.get(int(book.data.selected),"")
	if issue:
		return issue
	return "每 15 秒观察 Git 和 Agent 进展" if project.path else "自由观察    ·    仅手动记录"

var status: Label
var queue_button: Button

func journal(number := -1, banner := ""):
	binding("巢记    ·    Nest Journal")
	var n: int = project.notes.size()
	label("P R O J E C T     /     %02d" % (int(book.data.selected)+1),60,70,180,20,12,GREY)
	button("＋ 关联项目",245,59,108,34,link_folder,SAND,PINE)
	var pick := OptionButton.new()
	pick.fit_to_longest_item = false
	pick.clip_text = true
	for p in book.data.projects:
		pick.add_item(p.name)
		pick.get_popup().set_item_tooltip(pick.item_count-1,p.path)
	pick.selected = int(book.data.selected)
	pick.item_selected.connect(pick_project)
	pick.tooltip_text = project.path
	for state in ["normal","hover","pressed","focus"]:
		pick.add_theme_stylebox_override(state,style(PINE,7))
	place(pick,58,103,296,37)
	if number < 0 or number >= n:
		number = n-1
	label("工作足迹   /   %d 个节点" % n,60,162,285,24,15)
	if n == 0:
		label("从一次拍摄开始，\n每个工作节点都会在这里留下足迹。",60,213,290,68,14,GREY)
	var first := maxi(0,mini(n-10,number-4))
	for i in range(first,mini(n,first+10)):
		var j := i-first
		var col := j if j < 5 else 9-j
		var x := 60+col*59
		var y := 196+(0 if j<5 else 53)+(col%2)*10
		var hex := Polygon2D.new()
		hex.polygon = PackedVector2Array([Vector2(0,22),Vector2(12,0),Vector2(38,0),Vector2(50,22),Vector2(38,44),Vector2(12,44)])
		hex.position = Vector2(x,y)
		hex.color = Color(PINE if i==number else ("548e89" if project.notes[i].bird<3 else "748937"))
		page.add_child(hex)
		button("%02d" % (i+1),x,y,50,44,journal.bind(i),"00000000",PAPER).tooltip_text = project.notes[i].title
	status = label(project_status(),60,327,293,25,13,GREY)
	button("手动拍摄",59,370,114,43,func(): begin({}),SAND,PINE)
	queue_button = button("待发现  %d   →" % project.waiting.size(),185,370,167,43,queue_page)
	var stamp := banner if banner else ("准备出发" if number < 0 else "第 %02d 次记录" % (number+1))
	label(stamp,440,65,270,29,15,RUST)
	if number < 0:
		label("下次，从这里继续",440,122,274,45,23)
		label("关联项目后，新的 Git 提交和 Agent 进展会成为候选记录。\n\n在镜头里拖动场景、调焦、拍照，再写下下一步。",440,188,270,174,16)
		button("返回望远镜",440,365,166,43,home)
		return
	var note: Dictionary = project.notes[number]
	photo(note,Vector2(note.pan[0],note.pan[1]),442,111,121,-4)
	label(note.date.replace(" ","\n"),580,122,132,51,14,GREY)
	var src := label(note.source,580,181,132,48,13)
	src.mouse_filter = Control.MOUSE_FILTER_PASS
	src.tooltip_text = note.get("evidence","")
	var details := RichTextLabel.new()
	details.add_theme_color_override("default_color",Color(PINE))
	details.add_theme_font_size_override("normal_font_size",15)
	place(details,439,251,286,122)
	details.add_text(note.title+"\n")
	details.push_color(Color(RUST))
	details.add_text("\n下次从这里继续\n")
	details.pop()
	details.add_text(note.next if note.next else "未填写下一步")
	button("‹",439,386,34,33,journal.bind((number+n-1)%n),SAND,PINE)
	button("›",479,386,34,33,journal.bind((number+1)%n),SAND,PINE)
	if project.path:
		button("打开项目目录  ↗",538,384,176,38,open_folder)
	else:
		button("关联工作项目  ＋",538,384,176,38,link_folder)

func open_folder():
	if DirAccess.dir_exists_absolute(project.path) and OS.shell_open(project.path) == OK:
		home()
	else:
		journal(-1,"项目目录暂时不可用")

var queue_index := 0
func queue_page(first := 0):
	screen("queue",Vector2i(600,421))
	sheet(14,15,570,380)
	label("待发现的工作节点",43,39,420,33,21)
	button("返回",486,34,69,33,journal,SAND,PINE)
	var rows: Array = project.waiting
	if rows.is_empty():
		label("还没有新的进展。你也可以随时拍照，\n记下今天完成的事。",47,127,481,98,17,GREY)
		button("开始取景",45,258,148,44,func(): begin({}))
		return
	queue_index = mini(first,int((rows.size()-1)/4)*4)
	for i in range(queue_index,mini(rows.size(),queue_index+4)):
		var item: Dictionary = rows[i]
		var y := 84+(i-queue_index)*62
		label(item.source,44,y,317,19,12,GREY)
		var title := label(item.title,44,y+20,321,26,15)
		title.mouse_filter = Control.MOUSE_FILTER_PASS
		title.tooltip_text = item.title
		button("取景",375,y+5,84,36,begin.bind(item))
		button("略过",470,y+5,80,36,skip.bind(item),SAND,PINE)
	if queue_index > 0:
		button("上一页",45,340,92,34,queue_page.bind(queue_index-4),SAND,PINE)
	if queue_index+4 < rows.size():
		button("下一页",454,340,92,34,queue_page.bind(queue_index+4),SAND,PINE)

func skip(e: Dictionary):
	remove_pending(e)
	persist()
	queue_page(queue_index)

func atlas():
	binding("图鉴    ·    Field Guide")
	mode = "atlas"
	var collected := {}
	for index in book.data.projects.size():
		var p: Dictionary = book.data.projects[index]
		for no in p.notes.size():
			var note: Dictionary = p.notes[no]
			var id := int(note.bird)
			if not collected.has(id) or note.date >= collected[id].note.date:
				collected[id] = {"note":note,"index":index,"no":no}
	label("收 集   /   %d  ·  6" % collected.size(),57,69,284,26,16)
	for i in 6:
		var x := 57+(i%3)*100
		var y := 129+int(i/3)*132
		if i%3 == 0:
			label(Book.PLACES[int(i/3)],x,y-26,237,22,13,GREY)
		if not collected.has(i):
			box(x,y,90,92,"e0d4ab",5)
			label("?",x,y+7,90,51,32,GREY,true)
			label("未发现",x,y+63,90,21,12,GREY,true)
		else:
			var found: Dictionary = collected[i]
			var photo_lens := Lens.new()
			photo_lens.setup(i,"photo",Vector2(found.note.pan[0],found.note.pan[1]))
			place(photo_lens,x,y,89,77)
			label(Book.BIRDS[i],x,y+77,90,22,12,PINE,true)
			button("",x,y,90,98,revisit.bind(found.index,found.no),"00000000").tooltip_text = "回看拍摄时的工作节点"
	button("下次探索    "+Book.PLACES[int(book.data.habitat)]+"    ⇄",57,384,289,35,habitat,SAND,PINE)
	var achieved := book.achieved()
	label("个人成就     %d / %d" % [achieved.count(true),achieved.size()],439,70,262,27,18)
	for i in achieved.size():
		var y := 118+58*i
		box(439,y,42,42,GOLD if achieved[i] else "d1c69e",24)
		label("★" if achieved[i] else "◇",439,y+6,42,36,20,PINE if achieved[i] else GREY,true)
		label(Book.BADGES[i],494,y,211,22,15,PINE if achieved[i] else GREY)
		label(Book.GOALS[i],494,y+23,225,25,13,GREY)

func revisit(index: int, no: int):
	book.data.selected = index
	persist()
	journal(no)

func smoke():
	await preload("res://tests/smoke.gd").new().run(self)
