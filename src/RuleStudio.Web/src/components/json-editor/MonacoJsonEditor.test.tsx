import { act, render } from '@testing-library/react';
import { useEffect, useRef } from 'react';
import { expect, test, vi } from 'vitest';

// The real component: the global setup replaces it with a text box.
vi.unmock('./MonacoJsonEditor');
vi.mock('./monaco', () => ({ bindSchema: () => () => undefined }));

interface FakeProps {
    value?: string;
    defaultValue?: string;
    onChange: (value: string) => void;
    onMount?: (editor: unknown) => void;
}

/** The text of the faked editor, and what typing into it does. */
const monaco = vi.hoisted(() => ({
    text: '',
    mountNow: true,
    mount: (): void => undefined,
    type: (text: string): void => {
        monaco.text = text;
    },
}));

// As @monaco-editor/react behaves: a `value` that differs from the text replaces it, in an effect, which may run after
// more has been typed. Every change of the text is reported, also one that was not typed.
vi.mock('@monaco-editor/react', () => ({
    Editor: ({ value, defaultValue, onChange, onMount }: FakeProps) => {
        const first = useRef(value ?? defaultValue ?? '');
        const change = useRef(onChange);
        change.current = onChange;
        useEffect(() => {
            monaco.text = first.current;
            monaco.type = (text) => {
                monaco.text = text;
                change.current(text);
            };
            monaco.mount = () => {
                onMount?.({
                    getValue: () => monaco.text,
                    setValue: (text: string) => {
                        monaco.type(text);
                    },
                });
            };
            if (monaco.mountNow) {
                monaco.mount();
            }
            // eslint-disable-next-line react-hooks/exhaustive-deps
        }, []);
        useEffect(() => {
            if (value !== undefined && value !== monaco.text) {
                monaco.text = value;
            }
        }, [value]);
        return null;
    },
}));

const { default: MonacoJsonEditor } = await import('./MonacoJsonEditor');

function setUp(initial: string) {
    monaco.mountNow = true;
    const onChange = vi.fn();
    const view = render(<MonacoJsonEditor label="JSON" value={initial} onChange={onChange} />);
    const show = (value: string) => {
        view.rerender(<MonacoJsonEditor label="JSON" value={value} onChange={onChange} />);
    };
    return { onChange, show };
}

test('a value that lags behind the typing does not replace what was typed since', () => {
    const { onChange, show } = setUp('');
    act(() => {
        monaco.type('a');
        monaco.type('ab');
    });

    show('a');

    expect(monaco.text).toBe('ab');
    show('ab');
    expect(monaco.text).toBe('ab');
    expect(onChange.mock.calls).toEqual([['a'], ['ab']]);
});

test('a value from outside replaces the text and is not reported as typed', () => {
    const { onChange, show } = setUp('{}');

    show('{"example":1}');

    expect(monaco.text).toBe('{"example":1}');
    expect(onChange).not.toHaveBeenCalled();
});

test('going back to an earlier text from outside works once the typing has arrived', () => {
    const { show } = setUp('');
    act(() => {
        monaco.type('a');
        monaco.type('ab');
    });
    show('ab');

    show('a');

    expect(monaco.text).toBe('a');
});

test('a value that arrives while the editor loads is shown once it is there', () => {
    monaco.mountNow = false;
    const onChange = vi.fn();
    const view = render(<MonacoJsonEditor label="JSON" value="" onChange={onChange} />);
    view.rerender(<MonacoJsonEditor label="JSON" value="late" onChange={onChange} />);

    act(() => {
        monaco.mount();
    });

    expect(monaco.text).toBe('late');
});
