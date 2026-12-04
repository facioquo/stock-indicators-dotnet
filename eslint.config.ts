// This config is TypeScript so the editor and `tsc` reject a bad rule entry
// or a mistyped key as you write it, in the same gate that checks the rest of
// the repository. ESLint loads it through `jiti`, which is why that dependency
// is here; removing it stops ESLint from reading this file at all.
//
// ESLint checks the code inside fenced blocks; markdownlint owns the Markdown
// around them, so only `@eslint/markdown`'s processor is used, not its rules.
import js from "@eslint/js";
import markdown from "@eslint/markdown";
import prettier from "eslint-config-prettier";
import { defineConfig, globalIgnores } from "eslint/config";
import vue from "eslint-plugin-vue";
import globals from "globals";
import tseslint from "typescript-eslint";

export default defineConfig(
  globalIgnores([
    "**/node_modules/",
    "**/dist/",
    "**/coverage/",
    "**/test-results/",
    "**/playwright-report/",
    "**/bin/",
    "**/obj/",
    "**/BenchmarkDotNet.Artifacts/",
    // Wrangler's local bundles; gitignored, but ESLint does not read .gitignore.
    "**/.wrangler/",
    // Vendored from an upstream skill repository; its own examples are not ours to restyle.
    ".agents/skills/vitepress/",
    ".claude/skills/",
    "docs/.vitepress/cache/",
    "docs/.vitepress/.temp/",
    "docs/.vitepress/public/",
    "docs/tests/results/"
  ]),
  js.configs.recommended,
  {
    // A fenced block is a virtual file such as README.md/0.ts that no tsconfig
    // includes, so the type-checked set covers real source files only.
    files: ["**/*.{ts,tsx,mts,cts,vue}"],
    ignores: ["**/*.md/**"],
    extends: [tseslint.configs.strictTypeChecked],
    languageOptions: {
      parserOptions: {
        projectService: true,
        tsconfigRootDir: import.meta.dirname,
        extraFileExtensions: [".vue"]
      }
    }
  },
  {
    // The Vue parser hands each `<script lang="ts">` block to the TypeScript
    // parser, so single-file components take the same type-checked set.
    files: ["**/*.vue"],
    ignores: ["**/*.md/**"],
    extends: [vue.configs["flat/recommended"]],
    languageOptions: {
      // Components render in the browser; `.ts` files leave `no-undef` to TypeScript.
      globals: globals.browser,
      parserOptions: {
        parser: tseslint.parser
      }
    }
  },
  markdown.configs.processor,
  {
    // Fenced TypeScript takes the same strict set without the rules that need types.
    files: ["**/*.md/*.{ts,tsx,mts,cts}"],
    extends: [tseslint.configs.strict]
  },
  {
    // Scoped to TypeScript, real and fenced: fenced JavaScript and the .md files
    // themselves do not load the typescript-eslint plugin this rule belongs to.
    files: ["**/*.{ts,tsx,mts,cts,vue}"],
    ignores: ["**/*.md/*.vue"],
    rules: {
      "@typescript-eslint/no-unused-vars": [
        "error",
        { argsIgnorePattern: "^_", varsIgnorePattern: "^_" }
      ]
    }
  },
  prettier
);
