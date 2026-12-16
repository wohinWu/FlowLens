extends TextureRect

const PLUMAGE = [
	preload("res://art/kingfisher.svg"), preload("res://art/wagtail.svg"),
	preload("res://art/redstart.svg"), preload("res://art/tit.svg"),
	preload("res://art/magpie.svg"), preload("res://art/longtail.svg")]
const WORLD = [preload("res://art/marsh.svg"), preload("res://art/forest.svg")]
var camera := false
var photo := false
var hover := false
var waiting := false
var sharp := false
var phase := 0.0
var pan := Vector2.ZERO
var focus := 9.0
var target := 65.0
var rim := Node2D.new()

func setup(id: int, mode: String, offset := Vector2.ZERO):
	mouse_filter = Control.MOUSE_FILTER_IGNORE
	expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	texture = WORLD[int(id / 3)]
	var m := ShaderMaterial.new()
	m.shader = preload("res://lens.gdshader")
	material = m
	camera = mode == "camera"
	photo = mode == "photo"
	m.set_shader_parameter("plumage", PLUMAGE[id])
	m.set_shader_parameter("photograph", photo)
	m.set_shader_parameter("idle", mode == "home")
	add_child(rim)
	rim.draw.connect(draw_rim)
	set_process(mode == "home")
	pan = offset
	refresh()

func _process(delta: float):
	phase += delta
	material.set_shader_parameter("phase", phase)

func aimed() -> bool:
	return absf(pan.x + 31) < 42 and absf(pan.y + 6) < 38

func adjust(offset: Vector2):
	pan = offset.clamp(Vector2(-178,-160),Vector2(178,160))
	refresh()

func refresh():
	sharp = absf(focus - target) <= 7
	material.set_shader_parameter("pan", pan)
	material.set_shader_parameter("blur", minf(26,absf(focus-target)*.44) if camera and not sharp else 0.)
	rim.queue_redraw()

func draw_rim():
	if photo:
		return
	var mid := size / 2
	var r := mid.x
	var thick := 10.0 if camera or hover else 3.0
	rim.draw_arc(mid,r-thick/2,0,TAU,160,Color("443b30") if camera or hover else Color("4b433596"),thick,true)
	rim.draw_arc(mid,r-1,0,TAU,160,Color("e6c784ce"),1.5,true)
	rim.draw_arc(mid,r-thick,0,TAU,160,Color("fff0c29c"),1.4,true)
	if camera:
		for i in 80:
			var d := Vector2.from_angle(TAU*i/80)
			rim.draw_line(mid+d*(r-3),mid+d*(r-(9 if i%5==0 else 6)),Color("cdbd82"),1,true)
		var ink := Color("c6fa89") if sharp and aimed() else Color("fff7dc")
		for i in 4:
			var x := Vector2.from_angle(i*PI/2)
			var y := x.orthogonal()
			var corner := mid+(x+y)*89
			var line := PackedVector2Array([corner-x*27,corner,corner-y*27])
			rim.draw_polyline(line,Color("23473799"),5,true)
			rim.draw_polyline(line,ink,2.5,true)
		rim.draw_circle(mid,8,ink,false,1.8,true)
	elif waiting:
		for star in [Vector3(49,-47,9),Vector3(64,-59,5)]:
			var points := PackedVector2Array()
			for i in 8:
				points.append(mid+Vector2(star.x,star.y)+Vector2.from_angle(i*PI/4)*star.z*(1 if i%2==0 else .36))
			rim.draw_colored_polygon(points,Color("fff6aa"))
