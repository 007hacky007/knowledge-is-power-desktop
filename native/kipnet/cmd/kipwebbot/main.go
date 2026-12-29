// kipwebbot joins through the bridge like the phone page does (WebRTC Direct).
// Each JSON line on stdin is sent as a game message; every frame received is
// printed as one JSON line.
package main

import (
	"bufio"
	"bytes"
	"context"
	crand "crypto/rand"
	"crypto/sha256"
	"encoding/hex"
	"encoding/json"
	"flag"
	"fmt"
	"image"
	"image/color"
	"image/jpeg"
	"os"
	"sync"
	"time"

	"kipnet/client"
)

var seeded bool

func newUID() string {
	var b [16]byte
	if seeded {
		for i := range b {
			b[i] = byte(rand.Intn(256))
		}
	} else {
		crand.Read(b[:])
	}
	b[6] = b[6]&0x0f | 0x40
	b[8] = b[8]&0x3f | 0x80
	return fmt.Sprintf("%x-%x-%x-%x-%x", b[0:4], b[4:6], b[6:8], b[8:10], b[10:])
}

func main() {
	url := flag.String("url", "", "join URL printed by kipbridge")
	uid := flag.String("uid", "", "device UID (random when empty)")
	auto := flag.Bool("auto", true, "do the page's join handshake: echo the interface version, request a player id")
	name := flag.String("name", "", "player name (Bot-<uid prefix> when empty)")
	start := flag.Bool("start", true, "press the start button when the game prompts for it")
	powerplays := flag.String("powerplays", "", "power play mode: empty = always pass (-1); all = use every power play type at least once (least used type first, valid targets) and clear the obstacles other players throw at this phone")
	answer := flag.String("answer", "random", "trivia answers: random, correct (uses the IsCorrect flags the host sends) or wrong")
	ppstate := flag.String("ppstate", "", "file shared by several bots; one line per power play type used, so the bots spread over the types")
	seed := flag.Int64("seed", 0, "seed for every random choice (category, answers, timings); 0 = random per run")
	flag.Parse()
	if *seed != 0 {
		rand.seed(*seed)
		seeded = true
	}
	if *uid == "" {
		*uid = newUID()
	}
	out := json.NewEncoder(os.Stdout)
	var outMu sync.Mutex
	emit := func(kind string, v map[string]any) {
		v["t"] = time.Now().Format("15:04:05.000")
		v["kind"] = kind
		outMu.Lock()
		out.Encode(v)
		outMu.Unlock()
	}
	_, params, err := client.ParseJoinURL(*url)
	if err != nil {
		emit("error", map[string]any{"msg": err.Error()})
		os.Exit(1)
	}
	c, err := client.Dial(context.Background(), params, client.Options{})
	if err != nil {
		emit("error", map[string]any{"msg": err.Error()})
		os.Exit(1)
	}
	if err := c.Hello(*uid); err != nil {
		emit("error", map[string]any{"msg": err.Error()})
		os.Exit(1)
	}
	emit("open", map[string]any{"uid": *uid})
	bot := newBot(c, *uid, *name, *start, emit)
	bot.ppMode = *powerplays
	bot.answerMode = *answer
	bot.ppState = *ppstate
	go func() {
		for {
			f, err := c.Next(context.Background())
			if err != nil {
				emit("closed", map[string]any{"msg": err.Error()})
				os.Exit(0)
			}
			switch {
			case f.Data != nil:
				sum := sha256.Sum256(f.Data)
				emit("content", map[string]any{"id": f.TransferID, "bytes": len(f.Data),
					"sha256": hex.EncodeToString(sum[:8])})
			case f.T == "msg":
				emit("recv", map[string]any{"json": json.RawMessage(f.JSON)})
				if *auto {
					bot.handle(f.JSON)
				}
			default:
				emit("host", map[string]any{"frame": json.RawMessage(f.Text)})
			}
		}
	}()
	in := bufio.NewScanner(os.Stdin)
	in.Buffer(make([]byte, 1<<20), 1<<20)
	for in.Scan() {
		line := in.Bytes()
		if len(line) == 0 {
			continue
		}
		if err := c.SendMsg(line); err != nil {
			emit("error", map[string]any{"msg": err.Error()})
			continue
		}
		emit("sent", map[string]any{"json": json.RawMessage(append([]byte(nil), line...))})
	}
	select {}
}

// bot is the page's game machine reduced to "any valid choice": it picks a free
// avatar, uploads a portrait, sends the profile, confirms the resource manifest and
// answers every question (web/js/game/machine.js is the reference).
type bot struct {
	c        *client.Client
	uid      string
	name     string
	start    bool
	emit     func(string, map[string]any)
	mu       sync.Mutex
	avatars  map[string]bool // avatar id -> available
	mine     string
	reqID    string
	reqAv    string
	profiled bool
	nextTID  int32
	have     map[string]bool
	required []string
	manifest bool
	nCats    int
	// open challenge answer (linking, sorting, guesstimate): sent once, by the timer the bot sets on the Begin
	// message (as the page does) or on the host's Request, whichever comes first.
	chalGen  int
	chalSent bool
	chalMsg  func() map[string]any
	// power play mode (see powerplay.go)
	ppMode     string
	answerMode string
	ppState    string
	pp         ppPhase
	ppUsed     map[int]int
	bombsHit   bool
}

var avatarIDs = []string{"COWGIRL", "GOFF", "HOTDOGMAN", "LOVER", "MOUNTAINEER", "SCIENTIST", "SPACEMAN", "MAGICIAN"}

func newBot(c *client.Client, uid, name string, start bool, emit func(string, map[string]any)) *bot {
	if name == "" {
		name = "Bot-" + uid[:4]
	}
	b := &bot{c: c, uid: uid, name: name, start: start, emit: emit, avatars: map[string]bool{},
		have: map[string]bool{}, nextTID: 1000 + rand.Int31n(900000)}
	go func() {
		for range time.Tick(time.Second) {
			b.mu.Lock()
			b.evalManifest()
			b.mu.Unlock()
		}
	}()
	return b
}

func (b *bot) send(v map[string]any) {
	raw, _ := json.Marshal(v)
	if err := b.c.SendMsg(raw); err != nil {
		b.emit("error", map[string]any{"msg": err.Error()})
		return
	}
	b.emit("sent", map[string]any{"json": json.RawMessage(raw)})
}

func (b *bot) later(d time.Duration, fn func()) {
	go func() {
		time.Sleep(d)
		b.mu.Lock()
		defer b.mu.Unlock()
		fn()
	}()
}

func portraitJPEG() []byte {
	img := image.NewRGBA(image.Rect(0, 0, 64, 64))
	for y := 0; y < 64; y++ {
		for x := 0; x < 64; x++ {
			img.Set(x, y, color.RGBA{uint8(x * 4), uint8(y * 4), 160, 255})
		}
	}
	var buf bytes.Buffer
	jpeg.Encode(&buf, img, &jpeg.Options{Quality: 70})
	return buf.Bytes()
}

func (b *bot) requestAvatar() {
	if b.reqID != "" || b.mine != "" {
		return
	}
	n := rand.Intn(len(avatarIDs))
	for i := range avatarIDs {
		id := avatarIDs[(n+i)%len(avatarIDs)]
		if a, ok := b.avatars[id]; ok && !a {
			continue
		}
		b.reqID, b.reqAv = newUID(), id
		b.send(map[string]any{"TypeString": "KnowledgeIsPower.ClientRequestAvatarMessage", "RequestID": b.reqID, "AvatarID": id, "Request": true})
		return
	}
}

// challenge opens a linking/sorting/guesstimate answer: intermediate answers go out one per second like a player
// working through the items, the final answer after them. The host's Request sends it early.
func (b *bot) challenge(steps []bool, final func() map[string]any) {
	b.chalGen++
	gen := b.chalGen
	b.chalSent = false
	b.chalMsg = final
	delay := time.Duration(1500+rand.Intn(1500)) * time.Millisecond
	for _, ok := range steps {
		ok := ok
		d := delay
		b.later(d, func() {
			if b.chalGen == gen && !b.chalSent {
				b.send(map[string]any{"TypeString": "KnowledgeIsPower.ClientChallengeIntermediateAnswer", "Correct": ok})
			}
		})
		delay += 700 * time.Millisecond
	}
	b.later(delay, func() { b.submitChallenge(gen) })
}

func (b *bot) submitChallenge(gen int) {
	if b.chalGen != gen || b.chalSent || b.chalMsg == nil {
		return
	}
	b.chalSent = true
	b.send(b.chalMsg())
}

func (b *bot) evalManifest() {
	if !b.manifest {
		return
	}
	reqs := []map[string]any{}
	for _, g := range b.required {
		if !b.have[g] {
			b.send(map[string]any{"TypeString": "RequestResourceMessage", "ResourceGUID": g})
			return
		}
		reqs = append(reqs, map[string]any{"GUID": g, "Rqrmnt": 1})
	}
	b.manifest = false
	b.send(map[string]any{"TypeString": "AllResourcesReceivedMessage", "Requirements": reqs})
}

func (b *bot) handle(raw []byte) {
	var m map[string]any
	if json.Unmarshal(raw, &m) != nil {
		return
	}
	ts, _ := m["TypeString"].(string)
	num := func(k string) float64 { v, _ := m[k].(float64); return v }
	str := func(k string) string { v, _ := m[k].(string); return v }
	b.mu.Lock()
	defer b.mu.Unlock()
	switch ts {
	case "InterfaceVersionMessage":
		b.send(map[string]any{"TypeString": "InterfaceVersionMessage", "InterfaceVersion": "KIP_2016-11-14-1222"})
		b.send(map[string]any{"TypeString": "ClientRequestPlayerIDMessage", "UID": b.uid})
	case "ClientQuizCommandMessage":
		switch int(num("action")) {
		case 31:
			// avatar select again (first join, or back at the front end after a game): forget the previous game's avatar and profile
			b.mine, b.reqID, b.reqAv, b.profiled = "", "", "", false
			b.send(map[string]any{"TypeString": "DeviceInfoMessage", "Response": 10, "DeviceSize": 0, "DeviceOS": 0,
				"DeviceModel": "kipwebbot", "DeviceType": "Handheld", "DeviceUID": b.uid, "DeviceOperatingSystem": "kipwebbot"})
			b.later(time.Duration(500+rand.Intn(1500))*time.Millisecond, b.requestAvatar)
		case 4:
			b.later(time.Second, func() { b.send(map[string]any{"TypeString": "ContinuePressedResponseMessage", "Response": 3}) })
		case 14:
			if b.start {
				b.later(time.Second, func() { b.send(map[string]any{"TypeString": "StartGameButtonPressedResponseMessage", "Response": 9}) })
			}
		}
	case "KnowledgeIsPower.ServerAvatarStatusMessage":
		if id := str("AvatarID"); id != b.mine {
			av, _ := m["Available"].(bool)
			b.avatars[id] = av
		}
	case "KnowledgeIsPower.ServerAvatarRequestResponseMessage":
		if str("RequestID") != b.reqID {
			return
		}
		id := b.reqAv
		b.reqID = ""
		if av, _ := m["Available"].(bool); !av || str("AvatarID") != id {
			b.avatars[id] = false
			b.later(300*time.Millisecond, b.requestAvatar)
			return
		}
		b.mine = id
		b.send(map[string]any{"TypeString": "KnowledgeIsPower.ClientConfirmAvatarMessage", "AvatarID": id})
		if !b.profiled {
			b.profiled = true
			jpg, tid, guid := portraitJPEG(), b.nextTID, newUID()
			b.nextTID++
			b.send(map[string]any{"TypeString": "ClientImageResourceContentTransferMessage", "TransferID": tid, "ImageGUID": guid, "ImgType": 2})
			if err := b.c.SendContent(tid, jpg); err != nil {
				b.emit("error", map[string]any{"msg": err.Error()})
			}
			b.have[guid] = true
			b.send(map[string]any{"TypeString": "ClientPlayerProfileMessage", "playerName": b.name,
				"uppercasePlayerName": b.name, "deviceCultureName": "en-GB", "playerCardId": "CARD_1"})
		}
	case "ImageResourceContentTransferMessage":
		if g := str("ImageGUID"); g != "" {
			b.have[g] = true
		}
	case "ResourceRequirementsMessage":
		b.required = nil
		reqs, _ := m["Requirements"].([]any)
		for _, r := range reqs {
			if rm, ok := r.(map[string]any); ok {
				if g, _ := rm["GUID"].(string); g != "" && rm["Rqrmnt"] == float64(1) {
					b.required = append(b.required, g)
				}
			}
		}
		b.manifest = true
		b.evalManifest()
	case "ServerRequestEndOfGameFactCount", "KnowledgeIsPower.ServerRequestEndOfGameFactCount":
		b.send(map[string]any{"TypeString": "KnowledgeIsPower.ClientEndOfGameFactCount", "FactCount": 70})
	case "KnowledgeIsPower.ServerCategorySelectChoices":
		cs, _ := m["CategoryChoices"].([]any)
		b.nCats = len(cs)
	case "KnowledgeIsPower.ServerRequestCategorySelectChoice":
		b.later(time.Duration(1+rand.Intn(2))*time.Second, func() {
			b.send(map[string]any{"TypeString": "KnowledgeIsPower.ClientCategorySelectChoice", "ChosenCategoryIndex": rand.Intn(max(b.nCats, 1))})
		})
	case "KnowledgeIsPower.ServerBeginPowerPlayPhase":
		b.ppBegin(m)
	case "KnowledgeIsPower.ServerRequestPowerPlayChoice":
		if b.ppMode == "all" {
			b.ppRequest()
		} else {
			b.send(map[string]any{"TypeString": "KnowledgeIsPower.ClientPowerPlayChoice", "PowerPlaySlotIndex": -1, "TargetSlotIndex": []int{}})
		}
	case "KnowledgeIsPower.ServerBeginTriviaAnsweringPhase":
		b.triviaBegin(m)
	case "KnowledgeIsPower.ServerBeginGuesstimateAnsweringPhase":
		lo, hi := num("MinimumValue"), num("MaximumValue")
		iv := num("Interval")
		if iv <= 0 {
			iv = 1
		}
		mid := lo + float64(int((hi-lo)/2/iv+0.5))*iv
		b.challenge(nil, func() map[string]any {
			return map[string]any{"TypeString": "KnowledgeIsPower.ClientGuesstimateAnswer", "ClientGuesstimateAnswerValue": mid}
		})
	case "KnowledgeIsPower.ServerBeginLinkingAnsweringPhase":
		items, _ := m["LinkingAnswers"].([]any)
		type it struct {
			id    string
			match int
			side  int
		}
		var its []it
		for _, x := range items {
			a, _ := x.(map[string]any)
			id, _ := a["AnswerID"].(string)
			mi, _ := a["MatchIndex"].(float64)
			dir, _ := a["Direction"].(float64)
			its = append(its, it{id, int(mi), int(dir)})
		}
		var links []any
		var steps []bool
		for i, a := range its {
			if a.side != 2 && a.match >= 0 && a.match < len(its) && its[a.match].side == 2 {
				links = append(links, map[string]any{"FromID": a.id, "ToID": its[a.match].id, "Correct": true})
				steps = append(steps, true)
			}
			_ = i
		}
		b.challenge(steps, func() map[string]any {
			return map[string]any{"TypeString": "KnowledgeIsPower.ClientLinkingAnswer", "ClientLinkingCorrectAnswerCount": len(links), "ClientAnswers": links}
		})
	case "KnowledgeIsPower.ServerBeginSortingAnsweringPhase":
		items, _ := m["SortingAnswers"].([]any)
		leftID, rightID := str("LeftBucketID"), str("RightBucketID")
		var sorted []any
		var steps []bool
		for _, x := range items {
			a, _ := x.(map[string]any)
			id, _ := a["AnswerID"].(string)
			dir, _ := a["AnswerDirection"].(float64)
			bucket := rightID
			if int(dir) == 1 {
				bucket = leftID
			}
			sorted = append(sorted, map[string]any{"AnswerID": id, "AnswerBucketID": bucket, "Correct": true})
			steps = append(steps, true)
		}
		b.challenge(steps, func() map[string]any {
			return map[string]any{"TypeString": "KnowledgeIsPower.ClientSortingAnswer", "ClientSortingCorrectAnswerCount": len(sorted), "SortingAnswers": sorted}
		})
	case "KnowledgeIsPower.ServerRequestGuesstimateAnswer", "KnowledgeIsPower.ServerRequestLinkingAnswer", "KnowledgeIsPower.ServerRequestSortingAnswer":
		if b.chalMsg != nil && !b.chalSent {
			b.chalSent = true
			b.send(b.chalMsg())
		} else if !b.chalSent {
			// the Begin message was missed: answer with nothing so the host does not wait
			b.chalSent = true
			switch ts {
			case "KnowledgeIsPower.ServerRequestGuesstimateAnswer":
				b.send(map[string]any{"TypeString": "KnowledgeIsPower.ClientGuesstimateAnswer", "ClientGuesstimateAnswerValue": 0})
			case "KnowledgeIsPower.ServerRequestLinkingAnswer":
				b.send(map[string]any{"TypeString": "KnowledgeIsPower.ClientLinkingAnswer", "ClientLinkingCorrectAnswerCount": 0, "ClientAnswers": []any{}})
			default:
				b.send(map[string]any{"TypeString": "KnowledgeIsPower.ClientSortingAnswer", "ClientSortingCorrectAnswerCount": 0, "SortingAnswers": []any{}})
			}
		}
	}
}
