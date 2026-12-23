// AiBridge Relay Server - 公网中继服务器（单文件，Go 标准库，零依赖）
//
// 用途：让 AiBridge 的 Web 控制台与手机 Player 通过公网服务器中转通信，
//      从而可以在非局域网环境下操作手机（反向连接，穿透 NAT）。
//
// 运行：
//   go run relay-server.go                 # 默认监听 :8080
//   go run relay-server.go -addr :9000 -pwd mySecret   # 指定端口 + 全局口令
//   go build relay-server.go               # 编译单二进制，拷到服务器直接跑
//
// 端点约定（均 JSON）：
//   POST /register  {"deviceId","password"}                    设备上线（幂等）
//   GET  /poll      ?deviceId=&password=                       长轮询取命令（挂起至多 25s，poll 兼作心跳）
//   POST /command   {"deviceId","password","commandId","payload"}  下发命令（请求原文 JSON）
//   POST /result    {"deviceId","commandId","payload"}         设备回传执行结果
//   GET  /result    ?commandId=                                查询命令结果（空串=未就绪）
//   GET  /devices                                               在线设备列表
//   POST /artifact  {"deviceId","file","bytes"}                bytes 为 base64，上限 10MB（截图）
//   GET  /artifact  ?file=                                     下载产物（png/gif）
//
// 安全：-pwd 非空时所有请求必须带 X-Relay-Pwd 头；设备密码在 JSON/Query 中传递。
//       建议生产部署时置于 TLS 反向代理之后（nginx/caddy）。
package main

import (
	"encoding/base64"
	"encoding/json"
	"flag"
	"fmt"
	"log"
	"net/http"
	"strings"
	"sync"
	"time"
)

const (
	pollTimeoutMs    = 25000          // 长轮询挂起上限
	offlineAfter     = 60 * time.Second // 超过该时长无 poll 判离线
	resultTTL        = 10 * time.Minute // 结果保留时长
	artifactTTL      = 30 * time.Minute // 产物保留时长
	maxArtifactBytes = 10 << 20       // 10MB
)

// CommandMsg 下发给设备的命令
type CommandMsg struct {
	CommandId string `json:"commandId"`
	Payload   string `json:"payload"` // 请求原文 JSON（AIBridgeSelf*Request）
}

// Device 一台手机（Player）
type Device struct {
	DeviceId string
	Password string
	LastSeen time.Time
	CmdCh    chan CommandMsg
	Results  map[string]string // commandId -> 结果 JSON
}

// Artifact 产物（截图）
type Artifact struct {
	Bytes []byte
	Stamp time.Time
}

type relayServer struct {
	mu        sync.Mutex
	devices   map[string]*Device
	artifacts map[string]*Artifact
	globalPwd string
}

func main() {
	addr := flag.String("addr", ":8080", "listen address")
	pwd := flag.String("pwd", "", "optional global password (X-Relay-Pwd header)")
	flag.Parse()

	s := &relayServer{
		devices:   make(map[string]*Device),
		artifacts: make(map[string]*Artifact),
		globalPwd: *pwd,
	}

	http.HandleFunc("/register", s.handleRegister)
	http.HandleFunc("/poll", s.handlePoll)
	http.HandleFunc("/command", s.handleCommand)
	http.HandleFunc("/result", func(w http.ResponseWriter, r *http.Request) {
		if r.Method == http.MethodPost {
			s.handleResult(w, r)
		} else {
			s.handleResultGet(w, r)
		}
	})
	http.HandleFunc("/devices", s.handleDevices)
	http.HandleFunc("/artifact", s.handleArtifact)

	log.Printf("[relay] AiBridge relay server listening on %s (global password: %v)", *addr, *pwd != "")
	if err := http.ListenAndServe(*addr, nil); err != nil {
		log.Fatal("[relay] listen failed: ", err)
	}
}

// ---------- 鉴权与工具 ----------

func (s *relayServer) checkAuth(r *http.Request) bool {
	if s.globalPwd == "" {
		return true
	}
	return r.Header.Get("X-Relay-Pwd") == s.globalPwd
}

func writeJSON(w http.ResponseWriter, code int, v interface{}) {
	w.Header().Set("Content-Type", "application/json; charset=utf-8")
	w.WriteHeader(code)
	_ = json.NewEncoder(w).Encode(v)
}

func writeErr(w http.ResponseWriter, code int, msg string) {
	writeJSON(w, code, map[string]interface{}{"ok": false, "error": msg})
}

// getDevice 返回设备；不存在返回 nil
func (s *relayServer) getDevice(deviceId string) *Device {
	s.mu.Lock()
	defer s.mu.Unlock()
	return s.devices[deviceId]
}

// authenticate 校验设备存在 + 密码正确 + 在线（最近 poll 过）
func (s *relayServer) authenticate(deviceId, password string) *Device {
	d := s.getDevice(deviceId)
	if d == nil {
		return nil
	}
	if d.Password != password {
		return nil
	}
	if time.Since(d.LastSeen) > offlineAfter {
		return nil // 离线
	}
	return d
}

// cleanExpired 定期清理过期结果与产物（每次写操作时顺带清理）
func (s *relayServer) cleanExpired(now time.Time) {
	s.mu.Lock()
	defer s.mu.Unlock()
	for _, d := range s.devices {
		for cid, v := range d.Results {
			// 值格式 "ts|payload"，ts 超 TTL 则删除
			if idx := strings.IndexByte(v, '|'); idx >= 0 {
				var ts int64
				if _, err := fmt.Sscanf(v[:idx], "%d", &ts); err == nil && now.Unix()-ts > int64(resultTTL.Seconds()) {
					delete(d.Results, cid)
				}
			}
		}
	}
	for f, a := range s.artifacts {
		if now.Sub(a.Stamp) > artifactTTL {
			delete(s.artifacts, f)
		}
	}
}

// ---------- 端点实现 ----------

// POST /register {"deviceId","password"}
func (s *relayServer) handleRegister(w http.ResponseWriter, r *http.Request) {
	if !s.checkAuth(r) {
		writeErr(w, http.StatusUnauthorized, "unauthorized")
		return
	}
	var req struct {
		DeviceId string `json:"deviceId"`
		Password string `json:"password"`
	}
	if err := json.NewDecoder(r.Body).Decode(&req); err != nil {
		writeErr(w, http.StatusBadRequest, "invalid_json: "+err.Error())
		return
	}
	if req.DeviceId == "" {
		writeErr(w, http.StatusBadRequest, "deviceId required")
		return
	}
	s.mu.Lock()
	d, ok := s.devices[req.DeviceId]
	if !ok {
		d = &Device{
			DeviceId: req.DeviceId,
			Password: req.Password,
			CmdCh:    make(chan CommandMsg, 16),
			Results:  make(map[string]string),
		}
		s.devices[req.DeviceId] = d
	} else if d.Password != req.Password {
		s.mu.Unlock()
		writeErr(w, http.StatusUnauthorized, "wrong password")
		return
	}
	d.LastSeen = time.Now()
	s.mu.Unlock()
	s.cleanExpired(time.Now())
	writeJSON(w, http.StatusOK, map[string]interface{}{"ok": true, "deviceId": req.DeviceId})
}

// GET /poll?deviceId=&password=
func (s *relayServer) handlePoll(w http.ResponseWriter, r *http.Request) {
	if !s.checkAuth(r) {
		writeErr(w, http.StatusUnauthorized, "unauthorized")
		return
	}
	deviceId := r.URL.Query().Get("deviceId")
	password := r.URL.Query().Get("password")

	s.mu.Lock()
	d, ok := s.devices[deviceId]
	if !ok {
		s.mu.Unlock()
		writeErr(w, http.StatusNotFound, "device_not_found")
		return
	}
	if d.Password != password {
		s.mu.Unlock()
		writeErr(w, http.StatusUnauthorized, "wrong password")
		return
	}
	d.LastSeen = time.Now()
	ch := d.CmdCh
	s.mu.Unlock()

	select {
	case msg := <-ch:
		writeJSON(w, http.StatusOK, map[string]interface{}{
			"ok": true, "commandId": msg.CommandId, "payload": msg.Payload,
		})
	case <-time.After(pollTimeoutMs * time.Millisecond):
		writeJSON(w, http.StatusOK, map[string]interface{}{
			"ok": true, "commandId": "", "payload": "",
		})
	}
}

// POST /command {"deviceId","password","commandId","payload"}
func (s *relayServer) handleCommand(w http.ResponseWriter, r *http.Request) {
	if !s.checkAuth(r) {
		writeErr(w, http.StatusUnauthorized, "unauthorized")
		return
	}
	var req struct {
		DeviceId  string `json:"deviceId"`
		Password  string `json:"password"`
		CommandId string `json:"commandId"`
		Payload   string `json:"payload"`
	}
	if err := json.NewDecoder(r.Body).Decode(&req); err != nil {
		writeErr(w, http.StatusBadRequest, "invalid_json: "+err.Error())
		return
	}
	d := s.authenticate(req.DeviceId, req.Password)
	if d == nil {
		writeErr(w, http.StatusServiceUnavailable, "device_offline_or_unauthorized")
		return
	}
	if req.CommandId == "" || req.Payload == "" {
		writeErr(w, http.StatusBadRequest, "commandId and payload required")
		return
	}
	select {
	case d.CmdCh <- CommandMsg{CommandId: req.CommandId, Payload: req.Payload}:
		writeJSON(w, http.StatusOK, map[string]interface{}{"ok": true, "commandId": req.CommandId})
	default:
		writeErr(w, http.StatusServiceUnavailable, "device_queue_full")
	}
}

// POST /result {"deviceId","commandId","payload"}
func (s *relayServer) handleResult(w http.ResponseWriter, r *http.Request) {
	if !s.checkAuth(r) {
		writeErr(w, http.StatusUnauthorized, "unauthorized")
		return
	}
	var req struct {
		DeviceId  string `json:"deviceId"`
		CommandId string `json:"commandId"`
		Payload   string `json:"payload"`
	}
	if err := json.NewDecoder(r.Body).Decode(&req); err != nil {
		writeErr(w, http.StatusBadRequest, "invalid_json: "+err.Error())
		return
	}
	d := s.getDevice(req.DeviceId)
	if d == nil || req.CommandId == "" {
		writeErr(w, http.StatusBadRequest, "device_not_found or commandId required")
		return
	}
	s.mu.Lock()
	// 值带时间戳便于清理
	d.Results[req.CommandId] = fmt.Sprintf("%d|%s", time.Now().Unix(), req.Payload)
	s.mu.Unlock()
	writeJSON(w, http.StatusOK, map[string]interface{}{"ok": true})
}

// GET /result?commandId=
func (s *relayServer) handleResultGet(w http.ResponseWriter, r *http.Request) {
	if !s.checkAuth(r) {
		writeErr(w, http.StatusUnauthorized, "unauthorized")
		return
	}
	commandId := r.URL.Query().Get("commandId")
	if commandId == "" {
		writeErr(w, http.StatusBadRequest, "commandId required")
		return
	}
	s.mu.Lock()
	defer s.mu.Unlock()
	for _, d := range s.devices {
		if v, ok := d.Results[commandId]; ok {
			// v = "ts|payload"
			if idx := strings.IndexByte(v, '|'); idx >= 0 {
				payload := v[idx+1:]
				delete(d.Results, commandId)
				writeJSON(w, http.StatusOK, map[string]interface{}{"ok": true, "payload": payload})
				return
			}
		}
	}
	writeJSON(w, http.StatusOK, map[string]interface{}{"ok": true, "payload": ""})
}

// GET /devices
func (s *relayServer) handleDevices(w http.ResponseWriter, r *http.Request) {
	if !s.checkAuth(r) {
		writeErr(w, http.StatusUnauthorized, "unauthorized")
		return
	}
	s.mu.Lock()
	defer s.mu.Unlock()
	now := time.Now()
	list := make([]map[string]interface{}, 0, len(s.devices))
	for id, d := range s.devices {
		online := now.Sub(d.LastSeen) <= offlineAfter
		list = append(list, map[string]interface{}{
			"deviceId": id,
			"online":   online,
			"lastSeen": d.LastSeen.Unix(),
		})
	}
	writeJSON(w, http.StatusOK, map[string]interface{}{"ok": true, "devices": list})
}

// POST /artifact {"deviceId","file","bytes"} | GET /artifact?file=
func (s *relayServer) handleArtifact(w http.ResponseWriter, r *http.Request) {
	if !s.checkAuth(r) {
		writeErr(w, http.StatusUnauthorized, "unauthorized")
		return
	}
	switch r.Method {
	case http.MethodPost:
		var req struct {
			DeviceId string `json:"deviceId"`
			File     string `json:"file"`
			Bytes    string `json:"bytes"` // base64
		}
		if err := json.NewDecoder(r.Body).Decode(&req); err != nil {
			writeErr(w, http.StatusBadRequest, "invalid_json: "+err.Error())
			return
		}
		if req.File == "" || req.Bytes == "" {
			writeErr(w, http.StatusBadRequest, "file and bytes required")
			return
		}
		raw, err := base64.StdEncoding.DecodeString(req.Bytes)
		if err != nil {
			writeErr(w, http.StatusBadRequest, "invalid base64")
			return
		}
		if len(raw) > maxArtifactBytes {
			writeErr(w, http.StatusRequestEntityTooLarge, "artifact too large")
			return
		}
		ext := strings.ToLower(fileExt(req.File))
		if ext != ".png" && ext != ".gif" {
			writeErr(w, http.StatusBadRequest, "only png/gif allowed")
			return
		}
		s.mu.Lock()
		s.artifacts[req.File] = &Artifact{Bytes: raw, Stamp: time.Now()}
		s.mu.Unlock()
		s.cleanExpired(time.Now())
		writeJSON(w, http.StatusOK, map[string]interface{}{"ok": true})
	case http.MethodGet:
		file := r.URL.Query().Get("file")
		if file == "" {
			writeErr(w, http.StatusBadRequest, "file required")
			return
		}
		s.mu.Lock()
		a, ok := s.artifacts[file]
		s.mu.Unlock()
		if !ok {
			writeErr(w, http.StatusNotFound, "artifact_not_found")
			return
		}
		w.Header().Set("Content-Type", contentTypeFor(file))
		w.Header().Set("Cache-Control", "no-cache")
		w.WriteHeader(http.StatusOK)
		_, _ = w.Write(a.Bytes)
	default:
		writeErr(w, http.StatusMethodNotAllowed, "method not allowed")
	}
}

func fileExt(name string) string {
	idx := strings.LastIndexByte(name, '.')
	if idx < 0 {
		return ""
	}
	return name[idx:]
}

func contentTypeFor(name string) string {
	ext := strings.ToLower(fileExt(name))
	if ext == ".gif" {
		return "image/gif"
	}
	return "image/png"
}
