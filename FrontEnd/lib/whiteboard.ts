/** One whiteboard operation as broadcast over the classroom hub (strokes, shared text, clear, snapshot). */
export type WhiteboardPoint = { x: number; y: number };

export type WhiteboardOp = {
  type?: string;
  seq?: number;
  data?: string;
  from?: WhiteboardPoint;
  to?: WhiteboardPoint;
  text?: string;
  strokes?: WhiteboardOp[];
  strokeId?: string;
  __snapshot?: boolean;
};
