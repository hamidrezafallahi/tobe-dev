type LinkForm = {relatedCourseId:string;originalCourseId:string};
export function grammarCoursePayload(form:LinkForm): {relatedCourseId?:number} | null {
  if(form.relatedCourseId === form.originalCourseId) return {};
  if(!form.relatedCourseId) return {relatedCourseId:0};
  if(!/^[1-9]\d{0,9}$/.test(form.relatedCourseId)) return null;
  const id=Number(form.relatedCourseId); return id<=2147483647 ? {relatedCourseId:id} : null;
}