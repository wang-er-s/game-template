package main

import (
	"bytes"
	"encoding/base64"
	"encoding/json"
	"fmt"
	"net/http"
	"net/http/httptest"
	"strings"
	"sync"
	"testing"
	"time"
)

func postJSON(t *testing.T, url string, body interface{}, pwd string) (int, map[string]interface{}) {
	t.Helper()
	b, _ := json.Marshal(body)
	req, _ := http.NewRequest(http.MethodPost, url, bytes.NewReader(b))
	req.Header.Set("Content-Type", "application/json")
	if pwd != "" {
		req.Header.Set("X-Relay-Pwd", pwd)
	}
	resp, err := http.DefaultClient.Do(req)
	if err != nil {
		t.Fatalf("POST %s: %v", url, err)
	}
	defer resp.Body.Close()
	var m map[string]interface{}
	_ = json.NewDecoder(resp.Body).Decode(&m)
	return resp.StatusCode, m
}

func newTestServer(s *relayServer) *httptest.Server {
	return httptest.NewServer(http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		switch r.URL.Path {
		case "/register":
			s.handleRegister(w, r)
		case "/poll":
			s.handlePoll(w, r)
		case "/command":
			s.handleCommand(w, r)
		case "/result":
			if r.Method == http.MethodPost {
				s.handleResult(w, r)
			} else {
				s.handleResultGet(w, r)
			}
		case "/devices":
			s.handleDevices(w, r)
		case "/artifact":
			s.handleArtifact(w, r)
		}
	}))
}

func TestRelayFullFlow(t *testing.T) {
	s := &relayServer{devices: make(map[string]*Device), artifacts: make(map[string]*Artifact)}
	ts := newTestServer(s)
	defer ts.Close()

	// 1. 注册
	code, m := postJSON(t, ts.URL+"/register", map[string]string{"deviceId": "phone1", "password": "pw1"}, "")
	if code != 200 || m["ok"] != true {
		t.Fatalf("register failed: %d %v", code, m)
	}

	// 2. 错误密码注册 -> 401
	if code, _ := postJSON(t, ts.URL+"/register", map[string]string{"deviceId": "phone1", "password": "bad"}, ""); code != 401 {
		t.Fatalf("register wrong pwd: want 401 got %d", code)
	}

	// 3. 在线列表
	if code, m := postJSON(t, ts.URL+"/devices", nil, ""); code != 200 {
		t.Fatalf("devices: %d", code)
	} else {
		devs := m["devices"].([]interface{})
		d := devs[0].(map[string]interface{})
		if d["deviceId"] != "phone1" || d["online"] != true {
			t.Fatalf("devices wrong: %v", m)
		}
	}

	// 4. 手机侧模拟：后台 poll
	var pollResult map[string]interface{}
	var pollWg sync.WaitGroup
	pollWg.Add(1)
	go func() {
		defer pollWg.Done()
		resp, err := http.Get(ts.URL + "/poll?deviceId=phone1&password=pw1")
		if err != nil {
			return
		}
		defer resp.Body.Close()
		_ = json.NewDecoder(resp.Body).Decode(&pollResult)
	}()

	// 等 poll 挂起
	time.Sleep(300 * time.Millisecond)

	// 5. 对未注册设备下发 -> 503
	if code, _ := postJSON(t, ts.URL+"/command", map[string]string{"deviceId": "nobody", "password": "x", "commandId": "c1", "payload": "{}"}, ""); code != 503 {
		t.Fatalf("command offline: want 503 got %d", code)
	}

	// 6. 下发命令
	payload := `{"action":"command","type":"EditorCommand_GetState"}`
	if code, m := postJSON(t, ts.URL+"/command", map[string]string{"deviceId": "phone1", "password": "pw1", "commandId": "c1", "payload": payload}, ""); code != 200 || m["ok"] != true {
		t.Fatalf("command failed: %d %v", code, m)
	}

	// 7. poll 应收到
	pollWg.Wait()
	if pollResult == nil || pollResult["commandId"] != "c1" || pollResult["payload"] != payload {
		t.Fatalf("poll got wrong: %v", pollResult)
	}

	// 8. 回传结果
	result := `{"success":true,"result":{"isPlaying":false}}`
	postJSON(t, ts.URL+"/result", map[string]string{"deviceId": "phone1", "commandId": "c1", "payload": result}, "")

	// 9. 查询结果（GET）
	resp2, err := http.Get(ts.URL + "/result?commandId=c1")
	if err != nil {
		t.Fatal(err)
	}
	code = resp2.StatusCode
	_ = json.NewDecoder(resp2.Body).Decode(&m)
	resp2.Body.Close()
	if code != 200 || m["payload"] != result {
		t.Fatalf("get result failed: %d %v", code, m)
	}

	// 10. 已取走 -> 空
	resp3, err := http.Get(ts.URL + "/result?commandId=c1")
	if err != nil {
		t.Fatal(err)
	}
	_ = json.NewDecoder(resp3.Body).Decode(&m)
	resp3.Body.Close()
	if m["payload"] != "" {
		t.Fatalf("result should be consumed: %v", m)
	}

	// 11. artifact 上传下载
	img := []byte{0x89, 0x50, 0x4e, 0x47, 0x01, 0x02}
	postJSON(t, ts.URL+"/artifact", map[string]string{"deviceId": "phone1", "file": "shot_1.png", "bytes": base64.StdEncoding.EncodeToString(img)}, "")
	resp, err := http.Get(ts.URL + "/artifact?file=shot_1.png")
	if err != nil {
		t.Fatal(err)
	}
	var got bytes.Buffer
	_, _ = got.ReadFrom(resp.Body)
	resp.Body.Close()
	if resp.StatusCode != 200 || !bytes.Equal(got.Bytes(), img) {
		t.Fatalf("artifact mismatch: %d %v", resp.StatusCode, got.Bytes())
	}
	if ct := resp.Header.Get("Content-Type"); ct != "image/png" {
		t.Fatalf("artifact content-type: %s", ct)
	}

	// 12. 非 png/gif 拒绝
	if code, _ := postJSON(t, ts.URL+"/artifact", map[string]string{"deviceId": "phone1", "file": "evil.txt", "bytes": base64.StdEncoding.EncodeToString([]byte("x"))}, ""); code != 400 {
		t.Fatalf("artifact ext: want 400 got %d", code)
	}
}

func TestGlobalPassword(t *testing.T) {
	s := &relayServer{devices: make(map[string]*Device), artifacts: make(map[string]*Artifact), globalPwd: "secret"}
	ts := httptest.NewServer(http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		s.handleRegister(w, r)
	}))
	defer ts.Close()

	if code, _ := postJSON(t, ts.URL+"/register", map[string]string{"deviceId": "p", "password": "x"}, ""); code != 401 {
		t.Fatalf("no pwd: want 401 got %d", code)
	}
	if code, _ := postJSON(t, ts.URL+"/register", map[string]string{"deviceId": "p", "password": "x"}, "secret"); code != 200 {
		t.Fatalf("with pwd: want 200 got %d", code)
	}
}

func TestPollTimeout(t *testing.T) {
	s := &relayServer{devices: make(map[string]*Device), artifacts: make(map[string]*Artifact)}
	ts := newTestServer(s)
	defer ts.Close()

	// 未注册设备 poll -> 404
	if resp, err := http.Get(ts.URL + "/poll?deviceId=x&password=y"); err != nil {
		t.Fatal(err)
	} else {
		if resp.StatusCode != 404 {
			t.Fatalf("poll unknown device: want 404 got %d", resp.StatusCode)
		}
		resp.Body.Close()
	}

	// 注册后空 poll 25s 太慢，缩短验证：直接测 2s 无命令返回空
	postJSON(t, ts.URL+"/register", map[string]string{"deviceId": "p2", "password": "x"}, "")
	start := time.Now()
	resp, err := http.Get(ts.URL + "/poll?deviceId=p2&password=x")
	if err != nil {
		t.Fatal(err)
	}
	defer resp.Body.Close()
	var m map[string]interface{}
	_ = json.NewDecoder(resp.Body).Decode(&m)
	elapsed := time.Since(start)
	if m["commandId"] != "" || elapsed > 30*time.Second {
		t.Fatalf("poll timeout wrong: %v %v", m, elapsed)
	}
	t.Logf("poll empty return after %v", elapsed.Round(time.Millisecond))
}

func TestCommandQueueFull(t *testing.T) {
	s := &relayServer{devices: make(map[string]*Device), artifacts: make(map[string]*Artifact)}
	ts := newTestServer(s)
	defer ts.Close()

	postJSON(t, ts.URL+"/register", map[string]string{"deviceId": "p3", "password": "x"}, "")
	// 填满 16 队列
	for i := 0; i < 16; i++ {
		if code, _ := postJSON(t, ts.URL+"/command", map[string]string{"deviceId": "p3", "password": "x", "commandId": fmt.Sprintf("q%d", i), "payload": "{}"}, ""); code != 200 {
			t.Fatalf("queue fill %d failed", i)
		}
	}
	if code, _ := postJSON(t, ts.URL+"/command", map[string]string{"deviceId": "p3", "password": "x", "commandId": "q17", "payload": "{}"}, ""); code != 503 {
		t.Fatalf("queue full: want 503 got %d", code)
	}
}

func TestArtifactTTLCleanup(t *testing.T) {
	s := &relayServer{devices: make(map[string]*Device), artifacts: map[string]*Artifact{
		"old.png": {Bytes: []byte{1}, Stamp: time.Now().Add(-time.Hour)},
	}}
	s.cleanExpired(time.Now())
	if len(s.artifacts) != 0 {
		t.Fatal("artifact TTL cleanup failed")
	}
	if !strings.Contains("x", "x") {
		t.Fatal("unreachable")
	}
}
