export type AnswerKind = 'answered' | 'not_found' | 'sources_only';

export interface AssistantSource {
  number: number;
  type: 'product' | 'help';
  id: string;
  title: string;
  excerpt: string;
  price: number | null;
  stockQuantity: number | null;
  shopName: string | null;
  score: number;
}

export interface AssistantAnswer {
  question: string;
  kind: AnswerKind;
  answer: string;
  sources: AssistantSource[];
  notes: string[];
}
