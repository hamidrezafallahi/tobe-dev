export type PlacementClass = { classId:number; title:string; level:string; termName:string; courseId:number; courseName:string; deliveryMode:string; format:string; seatsLeft:number };
export function parsePublicClassId(value:unknown):number|null { return typeof value==="string"&&/^[1-9]\d{0,9}$/.test(value)&&Number(value)<=2147483647?Number(value):null; }
export function catalogClassHref(c:{classId:number;courseId?:number|null;seatsLeft:number}):string|undefined {
  return c.courseId ? `/courses/${c.courseId}#class-${c.classId}` : undefined;
}