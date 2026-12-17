const $ = (id) => document.getElementById(id);
const json = (url) => fetch(url).then((r) => {
  if (!r.ok) throw new Error(url + ": " + r.status);
  return r.json();
});
const img = (src) => Object.assign(new Image(), { src });

/* Tela de lâmpadas: reproduz os quadros gravados no núcleo do simulador.
   Cada quadro é [ciclo, 256 bits em hexadecimal, caracteres, número]. */
const PROGRAMS = {
  "01_sierpinski.asm": ["Triângulo de Sierpinski", "ASM", 7],
  "02_bolinha_quicando.asm": ["Bolinha quicando", "ASM", 14],
  "03_espiral.asm": ["Espiral", "ASM", 28],
  "04_crivo.c": ["Crivo de Eratóstenes", "C", 24],
  "05_pong.c": ["Pong", "C", 16],
  "06_regra30.py": ["Regra 30", "Python", 6],
  "07_helice.py": ["Hélice", "Python", 12],
  "08_ola_mundo.py": ["Olá, mundo", "Python", 3],
  "09_escada.c": ["Escada", "C", 1.5],
};

const ctx = $("screen").getContext("2d");
const lampOn = img("assets/lamp_on.png");
const lampOff = img("assets/lamp_off.png");
const reduced = matchMedia("(prefers-reduced-motion: reduce)");
let demos = [], demo, index = 0, playing = !reduced.matches, visible = true;
let last = 0, acc = 0, hold = 0, raf = 0;

function draw() {
  const [cycle, bits, chars, number] = demo ? demo.frames[index] : [0, "0".repeat(64), "", ""];
  ctx.imageSmoothingEnabled = false;
  for (let i = 0; i < 256; i++) {
    const on = (parseInt(bits[i >> 2], 16) >> (3 - (i & 3))) & 1;
    ctx.drawImage(on ? lampOn : lampOff, (i & 15) * 32, (i >> 4) * 32, 32, 32);
  }
  $("chars").value = chars;
  $("number").value = number;
  const atEnd = demo?.halted && index === demo.frames.length - 1;
  $("cycle").value = (atEnd ? demo.cycles : cycle).toLocaleString("pt-BR");
  $("seek").value = index;
}

function tick(now) {
  raf = 0;
  if (!playing || !visible || !demo) return;
  const dt = Math.min(now - last, 100) * Number($("speed").value);
  last = now;
  const end = demo.frames.length - 1;
  if (index === end) {
    hold += dt;
    if (hold > 2200) { index = 0; hold = 0; acc = 0; draw(); }
  } else {
    acc += dt * PROGRAMS[demo.file][2] / 1000;
    if (acc >= 1) {
      index = Math.min(end, index + Math.floor(acc));
      acc %= 1;
      draw();
    }
  }
  raf = requestAnimationFrame(tick);
}

function run() {
  $("play").textContent = playing ? "Pausar" : "Reproduzir";
  if (playing && visible && !raf) {
    last = performance.now();
    raf = requestAnimationFrame(tick);
  }
}

function select(next) {
  demo = next;
  index = playing ? 0 : demo.frames.length - 1;
  acc = hold = 0;
  $("seek").max = demo.frames.length - 1;
  $("source").textContent = demo.src;
  $("source-name").textContent = demo.file;
  for (const b of $("programs").querySelectorAll("button")) {
    b.setAttribute("aria-pressed", b.dataset.file === demo.file);
  }
  draw();
  run();
}

$("play").addEventListener("click", () => { playing = !playing; run(); });
$("seek").addEventListener("input", (e) => {
  playing = false;
  index = Number(e.target.value);
  draw();
  run();
});

new IntersectionObserver(([entry]) => {
  visible = entry.isIntersecting;
  run();
}).observe($("screen"));

Promise.all([json("data/demos.json"), lampOn.decode(), lampOff.decode()]).then(([data]) => {
  demos = data;
  for (const d of demos) {
    const [name, lang] = PROGRAMS[d.file];
    const b = document.createElement("button");
    b.type = "button";
    b.dataset.file = d.file;
    b.append(name, Object.assign(document.createElement("span"), { className: "lang", textContent: lang }));
    b.addEventListener("click", () => {
      playing = !reduced.matches;
      select(d);
      if (matchMedia("(max-width: 900px)").matches) {
        $("screen").scrollIntoView({ block: "center", behavior: reduced.matches ? "auto" : "smooth" });
      }
    });
    const li = document.createElement("li");
    li.append(b);
    $("programs").append(li);
  }
  select(demos[0]);
}).catch((e) => {
  console.error(e);
  $("error").hidden = false;
});

/* Instruções: a palavra de 16 bits como lâmpadas, com os campos do formato.
   Cada campo é [nome, bit mais alto, bit mais baixo]. */
const OP = ["opcode", 4, 0];
const ALU = [["D", 13, 11], ["B", 10, 8], ["A", 7, 5], OP];
const IMM = [["imediato", 15, 8], ["A", 7, 5], OP];
const MEM = [["endereço", 14, 8], ["A", 7, 5], OP];
const IND = [["B", 10, 8], ["A", 7, 5], OP];
const FIELDS = {
  NOP: [OP], HLT: [OP],
  ADD: ALU, SUB: ALU, AND: ALU, OR: ALU, XOR: ALU, NAND: ALU, NOR: ALU, XNOR: ALU,
  ADI: IMM, SUI: IMM, LDI: IMM, STR: MEM, LOD: MEM, STRX: IND, LODX: IND,
  IN: [["D", 13, 11], ["porta", 7, 5], OP],
  OUT: [["B", 10, 8], ["porta", 7, 5], OP],
  MOV: [["D", 13, 11], ["A", 7, 5], OP],
  JMP: [["alvo", 15, 8], OP],
  BRC: [["alvo", 15, 8], ["flag", 7, 5], OP],
  CFG: [["imediato", 15, 8], OP],
};

function showInstruction(ins) {
  $("isa-example").textContent = ins.ex;
  $("isa-bin").textContent = "0x" + parseInt(ins.word, 2).toString(16).toUpperCase().padStart(4, "0");
  $("isa-syntax").textContent = ins.syntax;
  $("isa-desc").textContent = ins.desc;
  $("isa-flags").textContent = ins.flags ? "Atualiza as flags" : "Não muda as flags";
  const word = $("word");
  word.replaceChildren();
  [...ins.word].forEach((bit) => {
    word.append(Object.assign(document.createElement("img"), {
      src: bit === "1" ? "assets/lamp_on.png" : "assets/lamp_off.png", alt: "", width: 16, height: 16,
    }));
  });
  const addField = (name, hi, lo, unused) => {
    const el = document.createElement("span");
    el.className = unused ? "field unused" : "field";
    el.style.gridColumn = `${16 - hi} / ${17 - lo}`;
    el.textContent = name;
    word.append(el);
  };
  let top = 15;
  for (const [name, hi, lo] of FIELDS[ins.m]) {
    if (top > hi) addField("", top, hi + 1, true);
    addField(name, hi, lo, false);
    top = lo - 1;
  }
  word.setAttribute("role", "img");
  word.setAttribute("aria-label", "Bits: " + ins.word);
  for (const b of $("isa-list").children) b.setAttribute("aria-pressed", b.textContent === ins.m);
}

json("data/isa.json").then((list) => {
  for (const ins of list) {
    const b = document.createElement("button");
    b.type = "button";
    b.textContent = ins.m;
    b.addEventListener("click", () => showInstruction(ins));
    $("isa-list").append(b);
  }
  showInstruction(list.find((i) => i.m === "ADD"));
}).catch(console.error);

/* Exemplos por linguagem */
const RESULTS = {
  asm: "Conta de 0 a 10 e envia cada número para a saída 1",
  c: "Envia para a saída 1 os termos de Fibonacci que cabem em 8 bits",
  py: "Envia para a saída 1 os números primos menores que 50",
};
const tabs = [...document.querySelectorAll('[role="tab"]')];
let samples = {};
function showLang(tab, focus) {
  for (const t of tabs) {
    t.setAttribute("aria-selected", t === tab);
    t.tabIndex = t === tab ? 0 : -1;
  }
  $("code-panel").setAttribute("aria-labelledby", tab.id);
  $("code-text").textContent = samples[tab.dataset.lang] ?? "";
  $("code-result").textContent = RESULTS[tab.dataset.lang];
  if (focus) tab.focus();
}
tabs.forEach((tab, i) => {
  tab.addEventListener("click", () => showLang(tab));
  tab.addEventListener("keydown", (e) => {
    const step = { ArrowRight: 1, ArrowLeft: -1 }[e.key];
    if (step) showLang(tabs[(i + step + tabs.length) % tabs.length], true);
  });
});
json("data/exemplos.json").then((data) => {
  samples = data;
  showLang(tabs[0]);
}).catch(console.error);
