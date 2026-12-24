import { Routes } from '@angular/router';

export const routes: Routes = [
  {
    path: '',
    redirectTo: 'documents',
    pathMatch: 'full'
  },
  {
    path: 'documents',
    loadComponent: () =>
      import('./features/documents/components/document-upload/document-upload')
        .then(m => m.DocumentUploadComponent)
  },
  {
    path: 'chat',
    loadComponent: () =>
      import('./features/chat/components/chat/chat')
        .then(m => m.Chat)
  }
];