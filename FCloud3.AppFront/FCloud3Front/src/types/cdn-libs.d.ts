// 渲染器库的类型声明
// 这些库通过 <script> 标签加载（生产环境自托管于 public/renderers，见 README「渲染器资源自托管」），不通过 npm 安装

declare global {
    const katex: {
        renderToString: (
            tex: string,
            options?: {
                throwOnError?: boolean;
                displayMode?: boolean;
            }
        ) => string;
    };

    const mermaid: {
        initialize: (config: {
            startOnLoad?: boolean;
            theme?: string;
        }) => void;
        render: (
            id: string,
            text: string
        ) => Promise<{ svg: string }>;
    };

    const Prism: {
        highlightAll: () => void;
        highlightElement: (element: Element) => void;
    };

    interface Window {
        katex: typeof katex;
        mermaid: typeof mermaid;
        Prism: typeof Prism;
    }
}

export {};
