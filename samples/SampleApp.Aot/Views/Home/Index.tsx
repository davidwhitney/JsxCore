"use server";

export const head = {
    title: "JsxCore Native AOT",
};

interface IndexModel {
    mode: string;
    renderedAt: string;
}

export default function Index({ model }: { model: IndexModel }) {
    return (
        <main>
            <h1>JsxCore ({model.mode})</h1>
            <p>Rendered at {model.renderedAt}</p>
        </main>
    );
}
