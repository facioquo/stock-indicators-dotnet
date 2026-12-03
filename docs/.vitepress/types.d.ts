declare module "*.vue" {
  import type { DefineComponent } from "vue";

  const component: DefineComponent;
  export default component;
}

declare module "vitepress-plugin-llms/vitepress-components/CopyOrDownloadAsMarkdownButtons.vue" {
  import type { DefineComponent } from "vue";

  const CopyOrDownloadAsMarkdownButtons: DefineComponent;
  export default CopyOrDownloadAsMarkdownButtons;
}
