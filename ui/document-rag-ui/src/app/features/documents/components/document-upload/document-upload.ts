import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import {
  DocumentDto,
  DocumentService
} from '../../services/document';

@Component({
  selector: 'app-document-upload',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './document-upload.html'
})
export class DocumentUploadComponent implements OnInit {
  private documentService = inject(DocumentService);

  documents = signal<DocumentDto[]>([]);
  selectedFile?: File;
  loading = signal(false);
  errorMessage = signal('');

  ngOnInit(): void {
    this.loadDocuments();
  }

  onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    this.selectedFile = input.files?.[0];
    this.errorMessage.set('');

    if (this.selectedFile &&
        !this.selectedFile.name.toLowerCase().endsWith('.pdf')) {
      this.errorMessage.set('Only PDF files are allowed.');
      this.selectedFile = undefined;
    }
  }

  upload(): void {
    if (!this.selectedFile || this.loading()) return;

    this.loading.set(true);
    this.errorMessage.set('');

    this.documentService.upload(this.selectedFile).subscribe({
      next: () => {
        this.selectedFile = undefined;
        this.loadDocuments();
      },
      error: error => {
        this.errorMessage.set(
          error.error?.message ?? 'Document upload failed.'
        );
        this.loading.set(false);
      },
      complete: () => {
        this.loading.set(false);
      }
    });
  }

  loadDocuments(): void {
    this.documentService.getAll().subscribe({
      next: result => this.documents.set(result),
      error: () => this.errorMessage.set('Unable to load documents.')
    });
  }

  deleteDocument(id: string): void {
    this.documentService.delete(id).subscribe({
      next: () => this.loadDocuments(),
      error: () => this.errorMessage.set('Unable to delete document.')
    });
  }
}