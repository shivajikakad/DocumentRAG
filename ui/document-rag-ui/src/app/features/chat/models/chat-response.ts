
export interface ChatSource {
  documentId: string;
  chunkId: string;
  chunkIndex: number;
  content: string;
  distance: number;
}

export interface ChatResponse {
  answer: string;
  sources: ChatSource[];
}
