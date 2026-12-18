import { Children, cloneElement, isValidElement, useId } from "react";

const CONTROL_TAGS = new Set(["input", "select", "textarea"]);

// A labelled form control. Links the <label> to the first input/select/textarea child via a
// generated id, so clicking the label focuses the control and screen readers announce it —
// a bare <label> next to an <input> does neither. Any other children (hints, captions) render
// after the control, unchanged.
export default function Field({ label, children, className = "", style }) {
  const id = useId();
  let linked = false;
  const content = Children.map(children, (child) => {
    if (!linked && isValidElement(child) && CONTROL_TAGS.has(child.type)) {
      linked = true;
      return cloneElement(child, { id: child.props.id || id });
    }
    return child;
  });
  const controlId = Children.toArray(children).find((c) => isValidElement(c) && CONTROL_TAGS.has(c.type))?.props.id || id;

  return (
    <div className={`field ${className}`.trim()} style={style}>
      {label != null && <label htmlFor={controlId}>{label}</label>}
      {content}
    </div>
  );
}
