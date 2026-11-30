import { defineConfig } from 'vite';
import { resolve } from 'path';

export default defineConfig({
  build: {
    outDir: resolve(__dirname, 'wwwroot/dist'),
    emptyOutDir: true,
    lib: {
      entry: resolve(__dirname, 'TypeScript/main.ts'),
      name: 'EduScopeBundle',
      fileName: () => 'bundle.iife.js',
      formats: ['iife']
    },
    rollupOptions: {
      output: {
        assetFileNames: 'bundle[extname]'
      }
    }
  }
});
