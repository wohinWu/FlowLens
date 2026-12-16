extends RefCounted

const PLACES = ["芦苇浅湾", "松间溪谷"]
const BIRDS = ["普通翠鸟", "白鹡鸰", "红尾水鸲", "黄腹山雀", "红嘴蓝鹊", "银喉长尾山雀"]
const BADGES = ["初次目击", "再遇故友", "林水之间", "扎下根来", "六羽齐聚"]
const GOALS = ["第一次拍摄入册", "记录同种鸟两次", "探索两处栖息地", "同一项目记录五个节点", "收集全部六种鸟"]

var data: Dictionary
var path: String
var project: Dictionary:
	get: return data.projects[int(data.selected)]

func _init(file := "user://journal.json"):
	path = file
	for candidate in [path, path + ".bak"]:
		if not FileAccess.file_exists(candidate):
			continue
		var state = JSON.parse_string(FileAccess.get_file_as_string(candidate))
		if state is Dictionary and state.get("version") == 1 and state.get("projects") is Array and not state.projects.is_empty():
			data = state
			return
	data = {"version":1, "habitat":0, "selected":0, "projects":[], "pin":true}
	link("")
	var intro := event("intro", "初次见面", "第一次在芦苇浅湾练习拍鸟", "翻开巢记，关联一个正在做的项目。")
	intro.bird = 0
	project.waiting.append(intro)

func save() -> bool:
	var temp := path + ".tmp"
	var file := FileAccess.open(temp, FileAccess.WRITE)
	if not file:
		return false
	file.store_string(JSON.stringify(data, "\t"))
	file.flush()
	var ok := file.get_error() == OK
	file.close()
	if not ok:
		return false
	if FileAccess.file_exists(path):
		if DirAccess.rename_absolute(path, path + ".bak") != OK:
			return false
	return DirAccess.rename_absolute(temp, path) == OK

func link(folder: String):
	for i in data.projects.size():
		if data.projects[i].path == folder:
			data.selected = i
			return
	data.selected = data.projects.size()
	data.projects.append({"name":folder.get_file() if folder else "自由观察",
		"path":folder, "head":null, "seen":{}, "notes":[], "waiting":[]})

static func event(id: String, source: String, title: String, next: String) -> Dictionary:
	return {"id":id, "source":source, "title":title, "next":next, "bird":-1}

func apply(p: Dictionary, scan: Dictionary) -> bool:
	var changed: bool = p.head != scan.head
	p.head = scan.head
	for e in scan.items:
		if not p.seen.has(e.id):
			p.seen[e.id] = true
			p.waiting.append(e)
			changed = true
	return changed

func notes() -> Array:
	var all := []
	for p in data.projects:
		all.append_array(p.notes)
	return all

func discovery(e: Dictionary) -> int:
	if int(e.bird) < 0:
		var pool := []
		var fresh := []
		var seen := notes().map(func(n): return int(n.bird))
		for i in 3:
			var id := int(data.habitat) * 3 + i
			pool.append(id)
			if not seen.has(id):
				fresh.append(id)
		e.bird = fresh.pick_random() if fresh and randf() < 0.65 else pool.pick_random()
	return int(e.bird)

func collect(e: Dictionary, pan: Vector2):
	project.waiting.erase(e)
	e.pan = [pan.x, pan.y]
	e.date = Time.get_datetime_string_from_system(false, true).left(16)
	project.notes.append(e)

func achieved() -> Array:
	var all := notes()
	var unique := {}
	var places := {}
	for n in all:
		unique[int(n.bird)] = true
		places[int(int(n.bird) / 3)] = true
	return [all.size() > 0, unique.size() < all.size(), places.size() == 2,
		data.projects.any(func(p): return p.notes.size() >= 5), unique.size() == BIRDS.size()]

# This runs on a worker with a snapshot of the path and Git cursor.
static func observe(folder: String, last) -> Dictionary:
	var result := {"head":last, "items":[], "problem":""}
	if not DirAccess.dir_exists_absolute(folder):
		result.problem = "项目目录不可用"
		return result
	var git := folder.path_join(".git")
	if DirAccess.dir_exists_absolute(git) or FileAccess.file_exists(git):
		var lines := []
		var args := ["--no-pager","-C",folder,"log","-100","--first-parent",
			"--no-show-signature","--format=%H%x09%s","--encoding=UTF-8"]
		var exe := "/usr/bin/git" if OS.get_name() == "macOS" else "git"
		if OS.execute(exe, args, lines, false, false) == 0 and lines:
			var matched := false
			for row in str(lines[0]).split("\n", false):
				var fields := row.split("\t", true, 1)
				if fields.size() != 2:
					continue
				if result.items.is_empty():
					result.head = fields[0]
				if fields[0] == last:
					matched = true
					break
				result.items.append(event("git:" + fields[0], "Git · " + fields[0].left(7),
					fields[1].strip_edges(), "检查这次提交，写下下一步。"))
				if last == null:
					break
			if not matched and result.items.size() > 1:
				# A branch switch or rewritten history should not flood the journal.
				result.items.resize(1)
			result.items.reverse()
		else:
			result.problem = "暂无 Git 提交或 Git 不可用"
	var parent := DirAccess.open(folder)
	if not parent or parent.is_link(".flowlens") or parent.is_link(".flowlens/threads"):
		return result
	var root := folder.path_join(".flowlens/threads")
	if not DirAccess.dir_exists_absolute(root):
		return result
	var threads := DirAccess.open(root)
	if not threads:
		result.problem = "观察目录不可用"
		return result
	for id in threads.get_directories():
		var file := root.path_join(id).path_join("progress.json")
		if threads.is_link(id) or threads.is_link(file) or not FileAccess.file_exists(file):
			continue
		var stream := FileAccess.open(file, FileAccess.READ)
		if not stream or stream.get_length() > 2000000:
			result.problem = "进展文件不可读或过大"
			continue
		var json := JSON.new()
		if json.parse(stream.get_as_text()) != OK or not json.data is Dictionary or not json.data.get("attention_events") is Array:
			result.problem = "有一份进展暂时无法读取"
			continue
		for item in json.data.attention_events:
			if not item is Dictionary or not item.get("event_id") is String or not item.event_id:
				continue
			var title := str(item.get("title","")).strip_edges()
			var summary := str(item.get("summary","")).strip_edges()
			if title != summary and summary:
				title += ("。" if title else "") + summary
			if not title:
				continue
			var next := str(item.get("next_action","回到原对话，继续上次的工作。"))
			var entry := event("agent:" + id + ":" + item.event_id, "Agent · " + id, title.left(500), next.left(400))
			entry.evidence = str(item.get("evidence","")).left(400)
			result.items.append(entry)
	return result
