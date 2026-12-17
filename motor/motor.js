// Motor WWPU Mini (núcleo C# real em WebAssembly). Todos os caminhos são relativos a este arquivo.
let promessa = null;

export function carregar() {
  if (!promessa) {
    promessa = iniciar().catch((e) => {
      promessa = null; // permite tentar de novo
      throw e instanceof Error ? e : new Error(String(e));
    });
  }
  return promessa;
}

async function iniciar() {
  const { dotnet } = await import(new URL('./_framework/dotnet.js', import.meta.url).href);
  const rt = await dotnet.create();
  const exp = await rt.getAssemblyExports(rt.getConfig().mainAssemblyName);
  const p = exp.Motor.Ponte;

  const chamar = (f, ...args) => {
    try {
      return JSON.parse(f(...args));
    } catch (e) {
      throw new Error(e && e.message ? e.message : String(e));
    }
  };

  return Object.freeze({
    compilar: (fonte, linguagem) => chamar(p.Compilar, String(fonte), String(linguagem)),
    reiniciar: () => chamar(p.Reiniciar),
    rodar: (n) => chamar(p.Rodar, Math.max(0, Math.min(2147483647, Math.floor(Number(n) || 0)))),
    estado: () => chamar(p.Estado),
  });
}
