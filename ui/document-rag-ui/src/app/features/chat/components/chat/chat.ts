import {
  Component,
  OnInit,
  inject,
  signal
} from '@angular/core';

import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';

import {
  DocumentDto,
  DocumentService
} from '../../../documents/services/document';

import { ChatService } from '../../services/chat';
import { ChatMessage } from '../../models/chat-message';
import { ChatSource } from '../../models/chat-response';

@Component({
  selector: 'app-chat',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './chat.html',
  styleUrl: './chat.scss'
})
export class Chat implements OnInit {

  documentService = inject(DocumentService);
  private chatService = inject(ChatService);

  documents = signal<DocumentDto[]>([]);
  selectedDocumentIds = signal<string[]>([]);

  messages = signal<ChatMessage[]>([]);

  question = signal('');

  loading = signal(false);
  errorMessage = signal('');

  ngOnInit(): void {
    this.loadDocuments();
  }

  loadDocuments(): void {
    this.documentService.getAll().subscribe({
      next: documents => this.documents.set(documents),
      error: () => {
        this.errorMessage.set(
          'Unable to load uploaded documents.'
        );
      }
    });
  }

  toggleDocument(documentId: string): void {
    this.selectedDocumentIds.update(ids =>
      ids.includes(documentId)
        ? ids.filter(id => id !== documentId)
        : [...ids, documentId]
    );
  }

  documentName(documentId: string): string {
    return this.documents().find(document => document.id === documentId)?.fileName
      ?? documentId;
  }

  sendMessage(): void {

    const question = this.question().trim();

    if (!question || this.loading()) {
      return;
    }

    if (this.documents().length === 0) {
      this.errorMessage.set(
        'Please upload a document before asking questions.'
      );
      return;
    }

    this.errorMessage.set('');

    this.addMessage('user', question);

    this.question.set('');
    this.loading.set(true);

    this.chatService.ask({
      question,
      documentIds: this.selectedDocumentIds().length > 0
        ? this.selectedDocumentIds()
        : undefined
    }).subscribe({

      next: response => {

        this.addMessage(
          'assistant',
          response.answer,
          response.sources
        );

        this.loading.set(false);
      },

      error: error => {

        this.errorMessage.set(
          error.error?.error ??
          error.error?.message ??
          'Unable to get an answer. Please try again.'
        );

        this.loading.set(false);
      }
    });
  }

  onQuestionKeydown(event: Event): void {
    const keyboardEvent = event as KeyboardEvent;

    if (keyboardEvent.shiftKey) {
      return;
    }

    keyboardEvent.preventDefault();
    this.sendMessage();
  }

  private addMessage(
    role: 'user' | 'assistant',
    content: string,
    sources?: ChatSource[]
  ): void {

    const message: ChatMessage = {
      id: crypto.randomUUID(),
      role,
      content,
      sources,
      timestamp: new Date()
    };

    this.messages.update(messages => [
      ...messages,
      message
    ]);
  }

  clearChat(): void {
    this.messages.set([]);
    this.errorMessage.set('');
  }
}