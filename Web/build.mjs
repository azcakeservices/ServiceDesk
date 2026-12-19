import { build } from "esbuild";
import { copyFileSync } from "node:fs";
const outdir = "../Api/wwwroot";
await build({
  entryPoints: ["main.ts"],
  outdir,
  minify: true,
  bundle: true,
  loader: { ".html": "text" },
  define: { ngDevMode: "false" },
});
copyFileSync("index.html", outdir + "/index.html");
for (const subset of ["latin", "latin-ext"])
  copyFileSync(
    "node_modules/@fontsource-variable/inter/files/inter-" +
      subset +
      "-wght-normal.woff2",
    outdir + "/" + subset + ".woff2",
  );
copyFileSync(
  "node_modules/@fontsource-variable/inter/LICENSE",
  outdir + "/inter-license.txt",
);
