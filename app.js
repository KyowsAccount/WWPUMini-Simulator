const $ = (id) => document.getElementById(id);
const json = (url) => fetch(url).then((r) => {
  if (!r.ok) throw new Error(`${url}: ${r.status}`);
  return r.json();
});
const numero = (n) => n.toLocaleString("pt-BR");
const semMovimento = matchMedia("(prefers-reduced-motion: reduce)");
const APAGADA = "0".repeat(64);

/* Tela de lâmpadas: mesmo desenho do simulador (LampMatrixControl.cs),
   com textura, grade e o brilho em duas camadas sobre as acesas. */
const textura = { on: new Image(), off: new Image() };
textura.on.src = "assets/lamp_on.png";
textura.off.src = "assets/lamp_off.png";
const texturasProntas = Promise.all([textura.on.decode(), textura.off.decode()]);

function criarTela(canvas) {
  const ctx = canvas.getContext("2d");
  let bits = APAGADA;
  let pintavel = false;

  function pintar() {
    if (!pintavel) return;
    const lado = canvas.width;
    const s = lado / 16;
    ctx.imageSmoothingEnabled = false;
    ctx.fillStyle = "rgb(15 13 13)";
    ctx.fillRect(0, 0, lado, lado);
    const acesas = [];
    for (let i = 0; i < 256; i++) {
      const acesa = (parseInt(bits[i >> 2], 16) >> (3 - (i & 3))) & 1;
      const x = (i & 15) * s, y = (i >> 4) * s;
      ctx.drawImage(acesa ? textura.on : textura.off, x, y, s, s);
      if (acesa) acesas.push(x, y);
    }
    const traco = Math.max(1, Math.round(s / 24));
    ctx.fillStyle = "rgb(10 10 13 / 0.65)";
    for (let k = 0; k <= 16; k++) {
      const p = Math.min(Math.max(0, k * s - traco / 2), lado - traco);
      ctx.fillRect(p, 0, traco, lado);
      ctx.fillRect(0, p, lado, traco);
    }
    const fora = Math.max(2, s * 0.22), dentro = Math.max(1, s * 0.08);
    for (let k = 0; k < acesas.length; k += 2) {
      const x = acesas[k], y = acesas[k + 1];
      ctx.fillStyle = "rgb(255 173 41 / 0.14)";
      ctx.fillRect(x - fora, y - fora, s + fora * 2, s + fora * 2);
      ctx.fillStyle = "rgb(255 224 107 / 0.16)";
      ctx.fillRect(x - dentro, y - dentro, s + dentro * 2, s + dentro * 2);
    }
  }

  new ResizeObserver(() => {
    const lado = Math.max(16, Math.round((canvas.clientWidth * devicePixelRatio) / 16) * 16);
    if (canvas.width !== lado) canvas.width = canvas.height = lado;
    pintar();
  }).observe(canvas);
  texturasProntas.then(() => { pintavel = true; pintar(); });

  return (novos) => { bits = novos; pintar(); };
}

function mostrarDisplays(prefixo, caracteres, valor) {
  $(`${prefixo}-caracteres`).value = caracteres || "-".repeat(16);
  $(`${prefixo}-numero`).value = String(valor ?? "").padStart(3, "0");
}

/* Visor do início: toca os quadros gravados no núcleo do simulador.
   Cada quadro é [ciclo, tela em hexadecimal, caracteres, número]. */
const DEMOS = {
  "01_sierpinski.asm": { nome: "Triângulo de Sierpinski", fps: 7, hz: 600 },
  "02_bolinha_quicando.asm": { nome: "Bolinha quicando", fps: 14, hz: 600 },
  "03_espiral.asm": { nome: "Espiral", fps: 28, hz: 1000 },
  "04_crivo.c": { nome: "Crivo de Eratóstenes", fps: 24, hz: 2000 },
  "05_pong.c": { nome: "Pong", fps: 16, hz: 2000 },
  "06_regra30.py": { nome: "Regra 30", fps: 6, hz: 2000 },
  "07_helice.py": { nome: "Hélice", fps: 12, hz: 1000 },
  "08_ola_mundo.py": { nome: "Olá, mundo", fps: 3, hz: 120 },
  "09_escada.c": { nome: "Escada", fps: 1.5, hz: 600 },
};
const LINGUAGENS = { asm: "Assembly", c: "C", py: "Python" };
const extensao = (arquivo) => arquivo.split(".").pop();

const visor = {
  pintar: criarTela($("visor-tela")),
  demo: null,
  quadro: 0,
  tocando: !semMovimento.matches,
  visivel: true,
  ultimo: 0,
  acumulado: 0,
  espera: 0,
  raf: 0,
};

function desenharVisor() {
  const { demo, quadro } = visor;
  const [ciclo, tela, caracteres, valor] = demo.frames[quadro];
  visor.pintar(tela);
  mostrarDisplays("visor", caracteres, valor);
  const noFim = demo.halted && quadro === demo.frames.length - 1;
  $("visor-ciclo").value = numero(noFim ? demo.cycles : ciclo);
  $("visor-posicao").value = quadro;
}

function passarVisor(agora) {
  visor.raf = 0;
  if (!visor.tocando || !visor.visivel || !visor.demo) return;
  const dt = Math.min(agora - visor.ultimo, 100);
  visor.ultimo = agora;
  const fim = visor.demo.frames.length - 1;
  if (visor.quadro === fim) {
    visor.espera += dt;
    if (visor.espera > 2200) {
      visor.quadro = visor.espera = visor.acumulado = 0;
      desenharVisor();
    }
  } else {
    visor.acumulado += (dt * DEMOS[visor.demo.file].fps) / 1000;
    if (visor.acumulado >= 1) {
      visor.quadro = Math.min(fim, visor.quadro + Math.floor(visor.acumulado));
      visor.acumulado %= 1;
      desenharVisor();
    }
  }
  visor.raf = requestAnimationFrame(passarVisor);
}

function retomarVisor() {
  $("visor-pausa").textContent = visor.tocando ? "Pausar" : "Reproduzir";
  if (visor.tocando && visor.visivel && !visor.raf) {
    visor.ultimo = performance.now();
    visor.raf = requestAnimationFrame(passarVisor);
  }
}

function escolherDemo(demo) {
  visor.demo = demo;
  visor.quadro = visor.tocando ? 0 : demo.frames.length - 1;
  visor.acumulado = visor.espera = 0;
  $("visor-posicao").max = demo.frames.length - 1;
  for (const b of $("programas").querySelectorAll("button")) {
    b.setAttribute("aria-pressed", b.dataset.arquivo === demo.file);
  }
  desenharVisor();
  retomarVisor();
}

$("visor-pausa").addEventListener("click", () => {
  visor.tocando = !visor.tocando;
  retomarVisor();
});
$("visor-posicao").addEventListener("input", (e) => {
  if (!visor.demo) return;
  visor.tocando = false;
  visor.quadro = Number(e.target.value);
  desenharVisor();
  retomarVisor();
});
new IntersectionObserver(([entrada]) => {
  visor.visivel = entrada.isIntersecting;
  retomarVisor();
}).observe($("visor-tela"));

/* Bancada: compila e roda no núcleo C# do simulador, em WebAssembly.
   O motor só é baixado quando a pessoa aperta Rodar ou Passo. */
const EXEMPLOS = {
  asm: [{
    nome: "Uma lâmpada",
    hz: 3,
    fonte: `; Acende uma lâmpada da tela.
; Mude o x e o y (de 0 a 15) e aperte Rodar.

    LDI R1, 8       ; x
    LDI R2, 5       ; y
    OUT 3, R1       ; manda o x para a GPU
    OUT 5, R2       ; manda o y para a GPU
    LDI R3, 14      ; comando PND: desenha o ponto
    OUT 6, R3
    LDI R3, 4       ; comando MBS: mostra na tela
    OUT 6, R3
    HLT
`,
  }],
  c: [{
    nome: "Uma lâmpada",
    hz: 30,
    fonte: `// Acende uma lâmpada da tela.
// Mude o x e o y (de 0 a 15) e aperte Rodar.

void main() {
    pixel(8, 5);
    show();
}
`,
  }],
  py: [{
    nome: "Um X",
    hz: 120,
    fonte: `# Desenha um X na tela.
# Mude os números (de 0 a 15) e aperte Rodar.

line(0, 0, 15, 15)
line(15, 0, 0, 15)
show()
`,
  }],
};

const BAIXANDO = "Baixando o simulador. Só acontece na primeira vez.";

const MNEMONICOS = [
  "NOP", "ADD", "SUB", "AND", "OR", "XOR", "ADI", "SUI", "NAND", "NOR", "XNOR", "STR",
  "LOD", "IN", "OUT", "JMP", "BRC", "LDI", "MOV", "HLT", "CFG", "STRX", "LODX", "PAGE", "BANK",
];

const lab = {
  pintar: criarTela($("lab-tela")),
  motor: null,
  baixando: null,
  compilado: false,
  rodando: false,
  ultimo: 0,
  acumulado: 0,
  raf: 0,
  linha: 0,
  chave: "",
  rascunhos: new Map(), // o que a pessoa escreveu, por exemplo, para não perder ao trocar
};
const fonte = $("fonte");
const linguagem = () => document.querySelector('input[name="linguagem"]:checked').value;
const hz = () => Math.round(2000 ** ($("clock").value / 100));

function ajustarClock(valor) {
  $("clock").value = (Math.log(valor) / Math.log(2000)) * 100;
  mostrarClock();
}
function mostrarClock() {
  $("clock-valor").value = `${numero(hz())} Hz`;
}

function avisar(texto, erro = false) {
  $("situacao").textContent = texto;
  $("situacao").classList.toggle("erro", erro);
}

function lamparinas(el, total) {
  el.replaceChildren(...Array.from({ length: total }, () => document.createElement("i")));
}
function acender(el, valor) {
  const n = el.children.length;
  for (let k = 0; k < n; k++) el.children[k].classList.toggle("on", (valor >> (n - 1 - k)) & 1);
}

lamparinas($("palavra"), 16);
const regs = Array.from({ length: 8 }, (_, i) => {
  const li = document.createElement("li");
  li.innerHTML = `<span class="nome">R${i}</span><span class="bits" aria-hidden="true"></span><output>0</output>`;
  lamparinas(li.children[1], 8);
  $("registradores").append(li);
  return { bits: li.children[1], valor: li.children[2] };
});
const flags = ["PF", "NF", "ZF", "OF"].map((nome) => {
  const li = document.createElement("li");
  li.innerHTML = `<i aria-hidden="true"></i>${nome}<span class="so-leitor"> desligada</span>`;
  $("flags").append(li);
  return { nome, lampada: li.firstElementChild, texto: li.lastElementChild };
});

function marcar(linha, erro = false) {
  lab.linha = linha;
  const m = $("marcador");
  m.hidden = !linha;
  m.classList.toggle("erro", erro);
  posicionar();
}
function posicionar() {
  $("marcador").style.transform = `translateY(${12 + (lab.linha - 1) * 22 - fonte.scrollTop}px)`;
  $("numeros").style.transform = `translateY(${-fonte.scrollTop}px)`;
}
function mostrarLinha(linha) {
  const topo = (linha - 1) * 22;
  if (topo < fonte.scrollTop || topo + 46 > fonte.scrollTop + fonte.clientHeight) {
    fonte.scrollTop = Math.max(0, topo - fonte.clientHeight / 3);
  }
  posicionar();
}
function numerar() {
  const total = fonte.value.split("\n").length;
  $("numeros").textContent = Array.from({ length: total }, (_, i) => i + 1).join("\n");
  posicionar();
}

function pintarEstado(e) {
  lab.pintar(e.tela);
  mostrarDisplays("lab", e.caracteres, e.numero);
  acender($("palavra"), e.palavra);
  $("mnemonico").value = MNEMONICOS[e.palavra & 31] ?? "";
  $("pc").textContent = e.pc;
  $("ciclos").textContent = numero(e.ciclos);
  e.regs.forEach((valor, i) => {
    acender(regs[i].bits, valor);
    regs[i].valor.value = valor;
  });
  for (const f of flags) {
    f.lampada.classList.toggle("on", e.flags[f.nome]);
    f.texto.textContent = e.flags[f.nome] ? " ligada" : " desligada";
  }
  marcar(e.linha);
  if (e.linha && (!lab.rodando || hz() <= 30)) mostrarLinha(e.linha);
}

function limparEstado() {
  lab.pintar(APAGADA);
  mostrarDisplays("lab", "", null);
  acender($("palavra"), 0);
  $("mnemonico").value = "";
  $("pc").textContent = "0";
  $("ciclos").textContent = "0";
  for (const r of regs) { acender(r.bits, 0); r.valor.value = 0; }
  for (const f of flags) {
    f.lampada.classList.remove("on");
    f.texto.textContent = " desligada";
  }
  marcar(0);
}

function parar() {
  lab.rodando = false;
  cancelAnimationFrame(lab.raf);
  $("rodar").textContent = "Rodar";
}

function descartar() {
  parar();
  lab.compilado = false;
  marcar(0);
  $("gerado").hidden = true;
}

function baixarMotor() {
  lab.baixando ??= import("./motor/motor.js")
    .then(({ carregar }) => carregar())
    .then((m) => (lab.motor = m))
    .catch((e) => {
      lab.baixando = null;
      throw e;
    });
  return lab.baixando;
}

/** Garante motor baixado e programa compilado. Devolve false se não dá para rodar. */
async function preparar() {
  if (!lab.motor) {
    avisar(BAIXANDO);
    const pedido = lab.chave;
    for (const id of ["rodar", "passo", "reiniciar"]) $(id).disabled = true;
    try {
      await baixarMotor();
    } catch (e) {
      console.error(e);
      avisar("O simulador não baixou. Confira a conexão e recarregue a página.", true);
      return false;
    } finally {
      for (const id of ["rodar", "passo", "reiniciar"]) $(id).disabled = false;
    }
    if (lab.chave !== pedido) {
      avisar("Aperte Rodar.");
      return false;
    }
  }
  if (lab.compilado) return true;
  let r;
  try {
    r = lab.motor.compilar(fonte.value, linguagem());
  } catch (e) {
    avisar(`O compilador parou: ${e.message}`, true);
    return false;
  }
  if (!r.ok) {
    limparEstado();
    const [primeiro, ...resto] = r.erros;
    const mais = resto.length ? ` (e mais ${resto.length} ${resto.length > 1 ? "erros" : "erro"})` : "";
    avisar(`Linha ${primeiro.linha}: ${primeiro.mensagem}${mais}`, true);
    marcar(primeiro.linha, true);
    mostrarLinha(primeiro.linha);
    return false;
  }
  lab.compilado = true;
  $("gerado").hidden = !r.assembly;
  $("gerado-codigo").textContent = r.assembly ?? "";
  pintarEstado(lab.motor.estado());
  avisar(`Programa pronto, com ${r.palavras} ${r.palavras === 1 ? "instrução" : "instruções"}.`);
  return true;
}

function executar(n) {
  try {
    const e = lab.motor.rodar(n);
    pintarEstado(e);
    if (e.parado) {
      parar();
      avisar(`O programa chegou ao HLT em ${numero(e.ciclos)} ${e.ciclos === 1 ? "ciclo" : "ciclos"}.`);
    }
    return e;
  } catch (e) {
    descartar();
    avisar(`O programa parou: ${e.message}`, true);
    return null;
  }
}

function laco(agora) {
  if (!lab.rodando) return;
  lab.acumulado += (Math.min(agora - lab.ultimo, 100) * hz()) / 1000;
  lab.ultimo = agora;
  const n = Math.floor(lab.acumulado);
  if (n > 0) {
    lab.acumulado -= n;
    executar(n);
  }
  if (lab.rodando) lab.raf = requestAnimationFrame(laco);
}

$("rodar").addEventListener("click", async () => {
  if (lab.rodando) {
    parar();
    if (lab.linha) mostrarLinha(lab.linha);
    avisar("Pausado.");
    return;
  }
  if (!(await preparar()) || lab.rodando) return;
  if (lab.motor.estado().parado) pintarEstado(lab.motor.reiniciar());
  lab.rodando = true;
  lab.acumulado = 0;
  lab.ultimo = performance.now();
  $("rodar").textContent = "Pausar";
  avisar("Rodando.");
  lab.raf = requestAnimationFrame(laco);
});

$("passo").addEventListener("click", async () => {
  parar();
  if (!(await preparar())) return;
  if (lab.motor.estado().parado) {
    avisar("O programa já terminou. Aperte Reiniciar para ver de novo.");
    return;
  }
  const e = executar(1);
  if (e && !e.parado) avisar(e.linha ? `Próxima: linha ${e.linha}.` : "Um passo executado.");
});

$("reiniciar").addEventListener("click", async () => {
  parar();
  if (!(await preparar())) return;
  pintarEstado(lab.motor.reiniciar());
  avisar("De volta ao começo.");
});

fonte.addEventListener("input", () => {
  lab.rascunhos.set(lab.chave, fonte.value);
  numerar();
  if (lab.compilado || lab.linha) {
    descartar();
    avisar("Código alterado. Aperte Rodar.");
  }
});
fonte.addEventListener("scroll", posicionar);
$("clock").addEventListener("input", mostrarClock);

function carregarExemplo(indice) {
  const ex = EXEMPLOS[linguagem()][indice];
  descartar();
  lab.chave = `${linguagem()}:${indice}`;
  fonte.value = lab.rascunhos.get(lab.chave) ?? ex.fonte;
  fonte.scrollTop = fonte.scrollLeft = 0;
  numerar();
  ajustarClock(ex.hz);
  limparEstado();
  if (lab.motor) avisar("Aperte Rodar.");
  else if (lab.baixando) avisar(BAIXANDO);
  else avisar("Mude o código à vontade e aperte Rodar. O simulador só é baixado nesse momento.");
}
function listarExemplos(indice = 0) {
  $("exemplo").replaceChildren(
    ...EXEMPLOS[linguagem()].map((ex, i) => new Option(ex.nome, i, false, i === indice)),
  );
  carregarExemplo(indice);
}

$("exemplo").addEventListener("change", (e) => carregarExemplo(Number(e.target.value)));
for (const r of document.querySelectorAll('input[name="linguagem"]')) {
  r.addEventListener("change", () => listarExemplos());
}
listarExemplos();

$("visor-abrir").addEventListener("click", () => {
  if (!visor.demo) return;
  const lingua = extensao(visor.demo.file);
  document.querySelector(`input[name="linguagem"][value="${lingua}"]`).checked = true;
  listarExemplos(EXEMPLOS[lingua].findIndex((ex) => ex.arquivo === visor.demo.file));
  $("programar").scrollIntoView();
  $("rodar").focus({ preventScroll: true });
});

json("data/demos.json").then((demos) => {
  for (const demo of demos) {
    const { nome, hz: clock } = DEMOS[demo.file];
    const lingua = extensao(demo.file);
    EXEMPLOS[lingua].push({ nome, hz: clock, fonte: demo.src, arquivo: demo.file });
    $("exemplo").append(...(lingua === linguagem() ? [new Option(nome, EXEMPLOS[lingua].length - 1)] : []));

    const b = document.createElement("button");
    b.type = "button";
    b.dataset.arquivo = demo.file;
    b.append(nome, Object.assign(document.createElement("span"), {
      className: "lingua",
      textContent: LINGUAGENS[lingua],
    }));
    b.addEventListener("click", () => {
      visor.tocando = !semMovimento.matches;
      escolherDemo(demo);
      if (matchMedia("(max-width: 920px)").matches) $("visor-tela").scrollIntoView({ block: "center" });
    });
    const li = document.createElement("li");
    li.append(b);
    $("programas").append(li);
  }
  escolherDemo(demos[0]);
}).catch((e) => {
  console.error(e);
  $("visor-falha").hidden = false;
});

/* Instruções: a palavra de 16 bits em lâmpadas. Cada campo é [nome, bit mais alto, bit mais baixo]. */
const OP = ["opcode", 4, 0];
const ULA = [["D", 13, 11], ["B", 10, 8], ["A", 7, 5], OP];
const IMEDIATO = [["número", 15, 8], ["A", 7, 5], OP];
const MEMORIA = [["endereço", 14, 8], ["A", 7, 5], OP];
const INDIRETO = [["B", 10, 8], ["A", 7, 5], OP];
const CAMPOS = {
  NOP: [OP], HLT: [OP],
  ADD: ULA, SUB: ULA, AND: ULA, OR: ULA, XOR: ULA, NAND: ULA, NOR: ULA, XNOR: ULA,
  ADI: IMEDIATO, SUI: IMEDIATO, LDI: IMEDIATO, STR: MEMORIA, LOD: MEMORIA, STRX: INDIRETO, LODX: INDIRETO,
  IN: [["D", 13, 11], ["porta", 7, 5], OP],
  OUT: [["B", 10, 8], ["porta", 7, 5], OP],
  MOV: [["D", 13, 11], ["A", 7, 5], OP],
  JMP: [["destino", 15, 8], OP],
  BRC: [["destino", 15, 8], ["flag", 7, 5], OP],
  CFG: [["número", 15, 8], OP],
};

function mostrarInstrucao(ins) {
  $("isa-exemplo").textContent = ins.ex;
  $("isa-hex").textContent = "0x" + parseInt(ins.word, 2).toString(16).toUpperCase().padStart(4, "0");
  $("isa-sintaxe").textContent = ins.syntax;
  $("isa-descricao").textContent = ins.desc;
  $("isa-flags").textContent = ins.flags ? "Atualiza as flags" : "Não muda as flags";
  const palavra = $("isa-palavra");
  palavra.replaceChildren();
  for (const bit of ins.word) {
    palavra.append(Object.assign(document.createElement("img"), {
      src: bit === "1" ? "assets/lamp_on.png" : "assets/lamp_off.png",
      alt: "", width: 16, height: 16,
    }));
  }
  for (const [nome, alto, baixo] of CAMPOS[ins.m]) {
    const coluna = `${16 - alto} / ${17 - baixo}`;
    const chave = document.createElement("span");
    chave.className = "campo-bits";
    const rotulo = document.createElement("span");
    rotulo.className = "campo-nome";
    rotulo.textContent = nome;
    chave.style.gridColumn = rotulo.style.gridColumn = coluna;
    palavra.append(chave, rotulo);
  }
  palavra.setAttribute("role", "img");
  palavra.setAttribute("aria-label", `Bits: ${ins.word}`);
  for (const b of $("isa-lista").children) b.setAttribute("aria-pressed", b.textContent === ins.m);
}

json("data/isa.json").then((lista) => {
  for (const ins of lista) {
    const b = document.createElement("button");
    b.type = "button";
    b.textContent = ins.m;
    b.addEventListener("click", () => mostrarInstrucao(ins));
    $("isa-lista").append(b);
  }
  mostrarInstrucao(lista.find((i) => i.m === "ADD"));
}).catch(console.error);
